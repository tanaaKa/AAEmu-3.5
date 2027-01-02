using System.Collections;
using System.Collections.Concurrent;
using System.Data;
using AAEmu.Commons.Utils.DB;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.Id;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game.Expeditions;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Actions;
using AAEmu.Game.Models.Game.Quests;
using AAEmu.Game.Models.Game.Quests.Acts;
using AAEmu.Game.Models.Game.Quests.Static;
using AAEmu.Game.Models.Game.Quests.Templates;
using AAEmu.Game.Models.Game.Skills.Effects;
using AAEmu.Game.Models.Game.Skills.Static;
using MySql.Data.MySqlClient;

using NLog;

namespace AAEmu.Game.Models.Game.Char;

public class CharacterQuests(Character owner)
{
    private static Logger Logger { get; } = LogManager.GetCurrentClassLogger();
    private readonly List<uint> _removed = [];
    private readonly ConcurrentDictionary<uint, byte> _starting = new();
    private readonly Lock _completionLock = new();

    internal readonly record struct CompletionSaveState(ExpeditionMember Member, int ContributionPoint, bool IsContributionChanged, (uint Id, byte[] Body)[] Quests);

    private Character Owner { get; set; } = owner;
    public ConcurrentDictionary<uint, Quest> ActiveQuests { get; } = new();
    private Dictionary<uint, CompletedQuest> CompletedQuests { get; } = [];
    public bool IsLoaded { get; private set; }

    public bool HasQuest(uint questId)
    {
        return ActiveQuests.ContainsKey(questId);
    }

    /// <summary>
    /// Number of distinct completed quests in one quest category (achievement record kind
    /// <c>CompleteQuestCategory</c>). Repeatable quests are counted once because the completion
    /// bit is the source, not the number of hand-ins.
    /// </summary>
    public int CountCompletedQuestsInCategory(uint categoryId)
    {
        if (categoryId == 0)
            return 0;

        var count = 0;
        lock (_completionLock)
        {
            foreach (var block in CompletedQuests.Values)
            {
                for (var index = 0; index < 64; index++)
                {
                    if (!block.Body.Get(index))
                        continue;

                    var questId = block.Id * 64 + (uint)index;
                    if (QuestManager.Instance.GetTemplate(questId)?.CategoryId == categoryId)
                        count++;
                }
            }
        }

        return count;
    }

    public bool HasQuestCompleted(uint questId)
    {
        var questBlockId = questId / 64;
        var questBlockIndex = (int)(questId % 64);
        return CompletedQuests.TryGetValue(questBlockId, out var questBlock) && questBlock.Body.Get(questBlockIndex);
    }

    /// <summary>
    /// Takes away a quest pack whose quest is already handed in. A server that stopped before its last save could bring one back.
    /// </summary>
    public void RemoveLeftoverPack()
    {
        var pack = Owner.Inventory.GetEquippedBySlot(EquipmentItemSlot.Backpack);
        if (!PutDownBackpackEffect.LacksDropSkill(pack) || !IsLeftover(pack.TemplateId, QuestManager.Instance.GetTemplates()))
            return;

        Logger.Info($"[PACK] {Owner.Name} still carried {pack.TemplateId} of a finished quest, removed it");
        Owner.Inventory.Equipment.RemoveItem(ItemTaskType.Invalid, pack, true);
    }

    /// <returns>True if a finished quest should have taken the item back and no active quest needs it</returns>
    internal bool IsLeftover(uint itemId, IEnumerable<QuestTemplate> templates)
    {
        static IEnumerable<QuestActTemplate> Acts(IQuestTemplate template) => template.Components.Values.SelectMany(component => component.ActTemplates);

        if (ActiveQuests.Values.SelectMany(quest => Acts(quest.Template)).Any(act =>
                act is QuestActSupplyItem supply && supply.ItemId == itemId
                || act is QuestActObjItemGather gather && gather.ItemId == itemId
                || act is QuestActObjItemUse use && use.ItemId == itemId))
            return false;

        return templates.Any(template => HasQuestCompleted(template.Id) && Acts(template).Any(act =>
            act is QuestActSupplyItem { Cleanup: true } supply && supply.ItemId == itemId && supply.ParentComponent.KindId != QuestComponentKind.Reward));
    }

    /// <summary>
    /// A quest that hands out a trade pack needs a free back, otherwise the pack would be lost
    /// </summary>
    private bool CanAcceptSupplyItems(QuestTemplate template)
    {
        foreach (var component in template.GetComponents(QuestComponentKind.Supply))
        {
            foreach (var actTemplate in component.ActTemplates)
            {
                if (actTemplate is not QuestActSupplyItem supplyItem)
                    continue;

                if (ItemManager.Instance.IsAutoEquipTradePack(supplyItem.ItemId) &&
                    !Owner.Inventory.CanReplaceGliderInBackpackSlot())
                {
                    Logger.Trace($"User {Owner.Name} ({Owner.Id}) cannot accept Quest {template.Id}, backpack supply item {supplyItem.ItemId} cannot be equipped");
                    Owner.SendErrorMessage(ErrorMessageType.BackpackOccupied);
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>
    /// Starts a given quest from specific defined quest starter
    /// </summary>
    /// <param name="questId"></param>
    /// <param name="forcibly"></param>
    /// <param name="questAcceptorType"></param>
    /// <param name="acceptorId"></param>
    /// <returns></returns>
    public bool AddQuest(uint questId, bool forcibly = false, QuestAcceptorType questAcceptorType = QuestAcceptorType.Unknown, uint acceptorId = 0)
    {
        return TryAddQuest(questId, forcibly, questAcceptorType, acceptorId) == QuestStatusFailed.Succssed;
    }

    /// <summary>
    /// Starts a quest that the player asked for in the quest window and tells the client when it is refused
    /// </summary>
    /// <param name="questId"></param>
    /// <param name="npcObjId">ObjectId of the NPC, or 0</param>
    /// <param name="doodadObjId">ObjectId of the Doodad, or 0</param>
    /// <param name="sphereId">Id of the Sphere, or 0</param>
    /// <returns></returns>
    public bool AcceptRequestedQuest(uint questId, uint npcObjId, uint doodadObjId, uint sphereId)
    {
        QuestStatusFailed result;
        if (npcObjId > 0)
            result = TryAddQuestFromNpc(questId, npcObjId);
        else if (doodadObjId > 0)
            result = TryAddQuestFromDoodad(questId, doodadObjId);
        else if (sphereId > 0)
            result = TryAddQuest(questId, false, QuestAcceptorType.Sphere, sphereId);
        else
            result = TryAddQuest(questId, false, QuestAcceptorType.Unknown, 0);

        return TellWhenRefused(questId, result);
    }

    private bool TellWhenRefused(uint questId, QuestStatusFailed result)
    {
        if (result == QuestStatusFailed.Succssed)
            return true;

        Logger.Warn($"Quest {questId} refused for {Owner.Name}, {result}");
        Owner.SendPacket(new SCQuestContextFailedPacket(questId, result));
        return false;
    }

    private QuestStatusFailed TryAddQuest(uint questId, bool forcibly, QuestAcceptorType questAcceptorType, uint acceptorId)
    {
        // Several kills at the same moment can start the same hidden quest from different threads
        if (!_starting.TryAdd(questId, 0))
            return QuestStatusFailed.AlreadyHave;

        try
        {
            return StartNewQuest(questId, forcibly, questAcceptorType, acceptorId);
        }
        finally
        {
            _starting.TryRemove(questId, out _);
        }
    }

    /// <summary>
    /// Whether the character may start a quest now, without starting it
    /// </summary>
    private QuestStatusFailed CheckStart(QuestTemplate template)
    {
        if (ActiveQuests.ContainsKey(template.Id))
        {
            Logger.Info($"Duplicate quest {template.Id}, not added!");
            return QuestStatusFailed.AlreadyHave;
        }

        if (!template.IsForLevel(Owner.Level))
        {
            Logger.Trace($"User {Owner.Name} ({Owner.Id}) has level {Owner.Level}, Quest {template.Id} is for level {template.MinLevel} to {template.MaxLevel}");
            return QuestStatusFailed.UnitRequirementCheck;
        }

        if (!CanAcceptSupplyItems(template))
            return QuestStatusFailed.BackpackOccupied;

        // Check if start step components are active
        foreach (var component in template.GetComponents(QuestComponentKind.Start))
        {
            if (UnitRequirementsGameData.Instance.CanComponentRun(component, Owner))
                continue;

            Logger.Trace($"User {Owner.Name} ({Owner.Id}) does not meet requirements to start new Quest {template.Id}, ComponentId {component.Id}");
            return QuestStatusFailed.UnitRequirementCheck;
        }

        if (HasQuestCompleted(template.Id) && !template.Repeatable)
        {
            Logger.Warn($"Quest {template.Id} already completed for {Owner.Name}, not added!");
            return QuestStatusFailed.AlreadyCompleted;
        }

        return QuestStatusFailed.Succssed;
    }

    /// <summary>
    /// Checks the quest of an item before the item is used, because some of these items are used up
    /// </summary>
    internal SkillResult CheckStartFromItem(uint questId)
    {
        if (QuestManager.Instance.GetTemplate(questId) is not { } template)
            return SkillResult.Success;
        if (Owner.Level < template.MinLevel)
            return SkillResult.UrkLevel;

        return TellWhenRefused(questId, CheckStart(template)) ? SkillResult.Success : SkillResult.Failure;
    }

    private QuestStatusFailed StartNewQuest(uint questId, bool forcibly, QuestAcceptorType questAcceptorType, uint acceptorId)
    {
        var template = QuestManager.Instance.GetTemplate(questId);
        if (template == null)
        {
            Logger.Error($"Failed to start new Quest {questId}, invalid Id");
            return QuestStatusFailed.InvalidQuest;
        }

        if (!forcibly)
        {
            var refusal = CheckStart(template);
            if (refusal != QuestStatusFailed.Succssed)
                return refusal;
        }
        else if (ActiveQuests.ContainsKey(questId) || HasQuestCompleted(questId))
        {
            Logger.Info($"[GM] quest {questId}, added!");
            DropQuest(questId, true);
        }

        // Create new Quest Object
        var quest = new Quest(template, Owner)
        {
            Id = QuestIdManager.Instance.Take(Owner.Id),
            Status = QuestStatus.Invalid,
            Condition = QuestConditionObj.Progress,
            QuestAcceptorType = questAcceptorType,
            AcceptorId = acceptorId
        };

        // If there's still a timer running for this quest, remove it
        if (QuestManager.Instance.QuestTimeoutTask.Count != 0)
        {
            if (QuestManager.Instance.QuestTimeoutTask.TryGetValue(quest.Owner.Id, out var value))
            {
                value.Remove(questId);
            }
        }

        // Actually start the quest by setting step to Start and send the quest start packets
        var res = quest.StartQuest();
        if (!res)
        {
            // It is not one of the active quests yet, so only its id has to be given back
            QuestIdManager.Instance.Release((uint)quest.Id);
            return QuestStatusFailed.InvalidQuestStatus;
        }

        // Add it to the Active Quests
        ActiveQuests[quest.TemplateId] = quest;
        quest.Owner.SendDebugMessage($"[Quest] {Owner.Name}, quest {questId} added.");

        // Execute the first Step
        _ = quest.RunCurrentStep(); // We don't need the return value here

        quest.QuestInitialized();
        return QuestStatusFailed.Succssed;
    }

    /// <summary>
    /// Starts a Quest given by a NPC
    /// </summary>
    /// <param name="questId"></param>
    /// <param name="npcObjId">ObjectId of the NPC</param>
    /// <returns></returns>
    public bool AddQuestFromNpc(uint questId, uint npcObjId)
    {
        return TryAddQuestFromNpc(questId, npcObjId) == QuestStatusFailed.Succssed;
    }

    private QuestStatusFailed TryAddQuestFromNpc(uint questId, uint npcObjId)
    {
        var npc = Owner.ParentWorld.GetNpc(npcObjId);
        if (npc == null)
        {
            Logger.Warn($"[Quest] for player: {Owner.Name}, quest: {questId} failed to start: npc object {npcObjId} not found.");
            return QuestStatusFailed.InvalidNpcOrQuest;
        }
        Owner.CurrentTarget = npc;
        return TryAddQuest(questId, false, QuestAcceptorType.Npc, npc.TemplateId);
    }

    /// <summary>
    /// Starts a Quest given by a Doodad
    /// </summary>
    /// <param name="questId"></param>
    /// <param name="doodadObjId">ObjectId of the Doodad</param>
    /// <returns></returns>
    public bool AddQuestFromDoodad(uint questId, uint doodadObjId)
    {
        return TryAddQuestFromDoodad(questId, doodadObjId) == QuestStatusFailed.Succssed;
    }

    private QuestStatusFailed TryAddQuestFromDoodad(uint questId, uint doodadObjId)
    {
        var doodad = Owner.ParentWorld.GetDoodad(doodadObjId);
        if (doodad == null)
        {
            Logger.Warn($"[Quest] for player: {Owner.Name}, quest: {questId} failed to start: doodad object {doodadObjId} not found.");
            return QuestStatusFailed.InvalidDoodad;
        }
        return TryAddQuest(questId, false, QuestAcceptorType.Doodad, doodad.TemplateId);
    }

    /// <summary>
    /// Starts a Quest by entering a Sphere
    /// </summary>
    /// <param name="questId"></param>
    /// <param name="sphereId"></param>
    /// <returns></returns>
    public bool AddQuestFromSphere(uint questId, uint sphereId)
    {
        return AddQuest(questId, false, QuestAcceptorType.Sphere, sphereId);
    }

    /// <summary>
    /// Starts a Quest from a given Item and tells the client when it is refused
    /// </summary>
    /// <param name="questId"></param>
    /// <param name="itemTemplateId"></param>
    /// <returns></returns>
    public bool AddQuestFromItem(uint questId, uint itemTemplateId)
    {
        return TellWhenRefused(questId, TryAddQuest(questId, false, QuestAcceptorType.Item, itemTemplateId));
    }

    /// <summary>
    /// Starts a Quest from executing a Skill
    /// </summary>
    /// <param name="questId"></param>
    /// <param name="skillTemplateId"></param>
    /// <returns></returns>
    public bool AddQuestFromSkill(uint questId, uint skillTemplateId)
    {
        return AddQuest(questId, false, QuestAcceptorType.Skill, skillTemplateId);
    }

    /// <summary>
    /// Starts a Quest from a Buff
    /// </summary>
    /// <param name="questId"></param>
    /// <param name="buffTemplateId"></param>
    /// <returns></returns>
    public bool AddQuestFromBuff(uint questId, uint buffTemplateId)
    {
        return AddQuest(questId, false, QuestAcceptorType.Buff, buffTemplateId);
    }

    /// <summary>
    /// Has the stored rows of this quest deleted at the next save
    /// </summary>
    private void MarkRemoved(uint questId)
    {
        lock (_removed)
            _removed.Add(questId);
    }

    /// <summary>
    /// Removes a quest
    /// </summary>
    /// <param name="questId"></param>
    /// <param name="update"></param>
    /// <param name="forcibly"></param>
    public void DropQuest(uint questId, bool update, bool forcibly = false)
    {
        if (!ActiveQuests.TryGetValue(questId, out var quest)) { return; }

        quest.SkipUpdatePackets(); // make sure no further "update packets" are send to the player
        quest.Cleanup();
        quest.Drop(update);
        quest.FinalizeQuestActs();
        ActiveQuests.TryRemove(questId, out _);
        MarkRemoved(questId);

        if (forcibly)
        {
            SetCompletedQuestFlag(questId, false);
        }

        quest.Owner.SendDebugMessage($"[Quest] for player: {Owner.Name}, quest: {questId} removed.");
        Logger.Debug($"[Quest] for player: {Owner.Name}, quest: {questId} removed.");

        QuestManager.Instance.RemoveQuestTimer(Owner.Id, questId);

        QuestIdManager.Instance.Release((uint)quest.Id);
    }

    /// <summary>
    /// Helper function for /quest GM command
    /// </summary>
    /// <param name="questContextId"></param>
    /// <param name="step"></param>
    /// <param name="selectedReward"></param>
    /// <returns></returns>
    public bool SetStep(uint questContextId, uint step, int selectedReward = -1)
    {
        if (step > 8)
            return false;

        if (!ActiveQuests.TryGetValue(questContextId, out var quest))
            return false;

        if (selectedReward >= 0)
            quest.SelectedRewardIndex = selectedReward;
        quest.Step = (QuestComponentKind)step;
        return true;
    }

    /// <summary>
    /// Player manually tossed this quest item, checks if this action should remove the quest or not
    /// </summary>
    /// <param name="item"></param>
    public void OnQuestItemManuallyDestroyed(Item item)
    {
        // Check if the quest needs to be cancelled
        if (item.Template.LootQuestId <= 0)
            return;

        // Check all the quests
        var doDropQuest = false;
        foreach (var quest in ActiveQuests.Values.ToList())
        {
            // Go through the steps in reverse order starting from the currently active one
            // This is needed because it's possible for the same item to be used in multiple acts, but will only cancel
            // the quest if it's on a specific step in the quest progress
            // For example: "The Mad Scholar" ( 3544 ), where "Kyrios' Helm Fragment" ( 21500 ) would only cancel the
            // quest if it's happening on the quest supply part.
            // From what I think needs to happen is that the DropOnDestroy setting from the last used/active
            // is the only one that counts. If you encounter any setting, stop looking and evaluate that one.

            for (var step = quest.Step; step >= QuestComponentKind.Start; step--)
            {
                var currentComponents = quest.Template.GetComponents(step);
                foreach (var currentComponent in currentComponents)
                {
                    // Check if the item is related
                    foreach (var questActTemplate in currentComponent.ActTemplates)
                    {
                        var currentComponentAct = questActTemplate;

                        // QuestActConAcceptItem, QuestActObjItemGather, QuestActSupplyItem
                        if (currentComponentAct is IQuestActGenericItem iQuestActGenericItem && iQuestActGenericItem.ItemId == item.TemplateId)
                        {
                            if (iQuestActGenericItem.DropWhenDestroy)
                            {
                                doDropQuest = true;
                                break;
                            }
                            // it's a match, but we don't need to drop the quest, just exit
                            return;
                        }

                        // QuestActObjItemGroupGather
                        if (currentComponentAct is QuestActObjItemGroupGather questActObjItemGroupGather && QuestManager.Instance.CheckGroupItem(questActObjItemGroupGather.ItemGroupId, item.TemplateId))
                        {
                            if (questActObjItemGroupGather.DropWhenDestroy)
                            {
                                doDropQuest = true;
                                break;
                            }
                            // it's a match, but we don't need to drop the quest, just exit
                            return;
                        }

                        // QuestActObjItemGroupUse
                        if (currentComponentAct is QuestActObjItemGroupUse questActObjItemGroupUse && QuestManager.Instance.CheckGroupItem(questActObjItemGroupUse.ItemGroupId, item.TemplateId))
                        {
                            if (questActObjItemGroupUse.DropWhenDestroy)
                            {
                                doDropQuest = true;
                                break;
                            }
                            // it's a match, but we don't need to drop the quest, just exit
                            return;
                        }

                        // QuestActObjItemUse
                        if (currentComponentAct is QuestActObjItemUse questActObjItemUse && questActObjItemUse.ItemId == item.TemplateId)
                        {
                            if (questActObjItemUse.DropWhenDestroy)
                            {
                                doDropQuest = true;
                                break;
                            }
                            // it's a match, but we don't need to drop the quest, just exit
                            return;
                        }

                        if (doDropQuest)
                            break;
                    }

                    if (doDropQuest)
                        break;
                }
            }
            if (doDropQuest)
                break;
        }

        if (doDropQuest)
            Owner.Quests.DropQuest(item.Template.LootQuestId, true);
    }

    /// <summary>
    /// Sets given quest as (not) completed
    /// </summary>
    /// <param name="questId"></param>
    /// <param name="isCompleted"></param>
    /// <returns>Returns the CompletedQuest block that was changed</returns>
    public CompletedQuest SetCompletedQuestFlag(uint questId, bool isCompleted)
        => SetCompletedQuestFlag(questId, isCompleted, 0, out _, false);

    internal CompletedQuest SetCompletedQuestFlag(uint questId, bool isCompleted, int contributionReward, out bool contributionAwarded, bool handedIn = true)
    {
        // Calculate block and index
        var completedQuestBlockId = questId / 64;
        var completedQuestBlockIndex = (int)(questId % 64);
        CompletedQuest completedBlock;
        Expedition expedition = null;
        ExpeditionMember member = null;
        var wasCompleted = false;
        lock (_completionLock)
        {
            if (!CompletedQuests.TryGetValue(completedQuestBlockId, out completedBlock))
            {
                completedBlock = new CompletedQuest(completedQuestBlockId);
                CompletedQuests.Add(completedQuestBlockId, completedBlock);
            }
            wasCompleted = completedBlock.Body.Get(completedQuestBlockIndex);
            var award = contributionReward > 0 && isCompleted && (!wasCompleted || QuestManager.Instance.GetTemplate(questId) is { Repeatable: true });
            completedBlock.Body.Set(completedQuestBlockIndex, isCompleted);
            if (award)
            {
                expedition = Owner.Expedition;
                member = expedition?.AwardContributionPoint(Owner.Id, contributionReward);
            }
        }

        // Some achievements ask for the same quest several times, so a repeatable quest counts whenever it is handed in.
        // The load path sets the stored bits without going through here.
        if (isCompleted && (handedIn || !wasCompleted) && Owner.IsOnline)
            AchievementManager.Instance.ReportQuestCompleted(Owner, questId);

        contributionAwarded = member != null;
        if (contributionAwarded)
            expedition.SendPacket(new SCExpeditionMemberStatusChangedPacket(member, 0));
        return completedBlock;
    }

    internal CompletionSaveState CaptureCompletionSaveState()
    {
        lock (_completionLock)
        {
            var member = Owner.Expedition?.GetMember(Owner.Id);
            var completed = new (uint Id, byte[] Body)[CompletedQuests.Count];
            var index = 0;
            foreach (var quest in CompletedQuests.Values)
            {
                var body = new byte[8];
                quest.Body.CopyTo(body, 0);
                completed[index++] = (quest.Id, body);
            }
            return new CompletionSaveState(member, member?.ContributionPoint ?? 0, member is { ContributionPoint: > 0 } or { HasSpentContribution: true }, completed);
        }
    }

    /// <summary>
    /// Checks if a given quest is marked as completed
    /// </summary>
    /// <param name="questId"></param>
    /// <returns></returns>
    public bool IsQuestComplete(uint questId)
    {
        var completeId = questId / 64;
        if (!CompletedQuests.TryGetValue(completeId, out var completedQuest))
            return false;
        return completedQuest.Body[(int)(questId % 64)];
    }

    /// <summary>
    /// Sends the list of all active quests for the player (20 / packet)
    /// </summary>
    public void Send()
    {
        const int MaxEntriesPerPacket = 20;
        var quests = ActiveQuests.Values.OrderBy(quest => quest.Id).ToArray();
        if (quests.Length <= MaxEntriesPerPacket)
        {
            Owner.SendPacket(new SCQuestsPacket(quests));
            return;
        }

        for (var i = 0; i < quests.Length; i += MaxEntriesPerPacket)
        {
            var size = quests.Length - i >= MaxEntriesPerPacket ? MaxEntriesPerPacket : quests.Length - i;
            var res = new Quest[size];
            Array.Copy(quests, i, res, 0, size);
            Owner.SendPacket(new SCQuestsPacket(res));
        }
    }

    /// <summary>
    /// A stored quest that still waits for its cutscene
    /// </summary>
    private Quest _missedCinema;

    /// <summary>
    /// Plays the cutscene of a stored quest after login. Without it a player who left too early could never finish the quest.
    /// </summary>
    public void PlayMissedCinema()
    {
        var quest = _missedCinema;
        _missedCinema = null;
        if (quest != null && ActiveQuests.GetValueOrDefault(quest.TemplateId) == quest && quest.AwaitsCinema())
            quest.ReplayCinema();
    }

    /// <summary>
    /// Sends list of quest completed blocks (200 / packet)
    /// </summary>
    public void SendCompleted()
    {
        const int MaxEntriesPerPacket = 200;
        var completedQuests = CompletedQuests.Values.ToArray();
        if (completedQuests.Length <= MaxEntriesPerPacket)
        {
            Owner.SendPacket(new SCCompletedQuestsPacket(completedQuests));
            return;
        }

        for (var i = 0; i < completedQuests.Length; i += MaxEntriesPerPacket)
        {
            var size = completedQuests.Length - i >= MaxEntriesPerPacket ? MaxEntriesPerPacket : completedQuests.Length - i;
            var result = new CompletedQuest[size];
            Array.Copy(completedQuests, i, result, 0, size);
            Owner.SendPacket(new SCCompletedQuestsPacket(result));
        }
    }

    /// <summary>
    /// Resets all quests of a given types (used by ResetDailyQuests)
    /// </summary>
    /// <param name="questDetail"></param>
    /// <param name="sendIfChanged"></param>
    private void ResetQuests(QuestDetail[] questDetail, bool sendIfChanged = true)
    {
        foreach (var (completeBlockId, completeBlock) in CompletedQuests)
        {
            for (var blockIndex = 0; blockIndex < 64; blockIndex++)
            {
                var questId = completeBlockId * 64 + (uint)blockIndex;
                var q = QuestManager.Instance.GetTemplate(questId);
                // Skip unused Ids
                if (q == null)
                    continue;
                // Skip if quest still active
                if (HasQuest(questId))
                    continue;

                foreach (var qd in questDetail)
                {
                    if (q.DetailId == qd && completeBlock.Body[blockIndex])
                    {
                        completeBlock.Body.Set(blockIndex, false);
                        Logger.Info($"QuestReset by {Owner.Name}, reset {questId}");
                        if (sendIfChanged)
                        {
                            var body = new byte[8];
                            completeBlock.Body.CopyTo(body, 0);
                            Owner.SendPacket(new SCQuestContextResetPacket(questId, body, completeBlockId));
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// Loads the list of completed and active quests from the MySQL DB for this player 
    /// </summary>
    /// <param name="connection"></param>
    public void Load(MySqlConnection connection)
    {
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT * FROM completed_quests WHERE `owner` = @owner";
            command.Parameters.AddWithValue("@owner", Owner.Id);
            using (var reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    var quest = new CompletedQuest
                    {
                        Id = reader.GetUInt32("id"),
                        Body = new BitArray((byte[])reader.GetValue("data"))
                    };
                    CompletedQuests.Add(quest.Id, quest);
                }
            }
        }

        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT * FROM quests WHERE `owner` = @owner";
            command.Parameters.AddWithValue("@owner", Owner.Id);
            using (var reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    var questId = reader.GetUInt32("id");
                    var templateId = reader.GetUInt32("template_id");

                    var template = QuestManager.Instance.GetTemplate(templateId);
                    if (template == null)
                    {
                        Logger.Error($"Quest {templateId} by {Owner.Name} does not exist");
                        continue;
                    }

                    // Older versions could store a quest twice. The first row stays and the next save removes the other one.
                    if (ActiveQuests.ContainsKey(templateId))
                    {
                        Logger.Warn($"Quest {templateId} was stored twice for {Owner.Name}, keeping one");
                        MarkRemoved(templateId);
                        continue;
                    }

                    // Two characters can have the same quest id from older versions. The second one gets a new id and its old row goes away.
                    if (!QuestIdManager.Instance.Claim(questId, Owner.Id))
                    {
                        questId = QuestIdManager.Instance.Take(Owner.Id);
                        MarkRemoved(templateId);
                    }

                    var quest = new Quest(template, Owner)
                    {
                        Id = questId,
                        TemplateId = templateId,
                        Status = (QuestStatus)reader.GetByte("status")
                    };
                    var oldStatus = quest.Status;
                    quest.ReadData((byte[])reader.GetValue("data"));
                    // Older versions stored quests without a valid status and the client does not track those
                    quest.Status = oldStatus == QuestStatus.Invalid ? QuestStatus.Progress : oldStatus;
                    quest.LeaveReplacedStep();
                    if (quest.AwaitsCinema())
                        _missedCinema = quest;
                    ActiveQuests[quest.TemplateId] = quest;
                    quest.QuestInitialized();
                    quest.RequestEvaluation();
                }
            }
        }
        IsLoaded = true;
    }

    /// <summary>
    /// Saves list of active and completed quests to MySQL DB
    /// </summary>
    /// <param name="connection"></param>
    /// <param name="transaction"></param>
    internal void Save(MySqlConnection connection, MySqlTransaction transaction, CompletionSaveState completion)
    {
        uint[] removed;
        lock (_removed)
        {
            removed = [.. _removed];
            _removed.Clear();
        }

        if (removed.Length > 0)
            MySqlRows.DeleteRows(connection, transaction, "DELETE FROM quests WHERE (`owner`,`template_id`)",
                removed.Select(templateId => new object[] { Owner.Id, templateId }));

        MySqlRows.WriteChanged(connection, transaction, "REPLACE INTO completed_quests(`id`,`data`,`owner`)",
            completion.Quests.Select(quest => new object[] { quest.Id, quest.Body, Owner.Id }));
        MySqlRows.Write(connection, transaction, "REPLACE INTO quests(`id`,`template_id`,`data`,`status`,`owner`)",
            ActiveQuests.Values.Select(quest => new object[] { quest.Id, quest.TemplateId, quest.WriteData(), (byte)quest.Status, Owner.Id }));
    }

    /// <summary>
    /// Checks if the player needs to reset daily quests based on last leave time (for use during login only) 
    /// </summary>
    public void CheckDailyResetAtLogin()
    {
        // TODO: Put Server timezone offset in configuration file, currently using local machine midnight
        // var utcDelta = DateTime.Now - DateTime.UtcNow;
        // var isOld = (DateTime.Today + utcDelta - Owner.LeaveTime.Date) >= TimeSpan.FromDays(1);
        var isOld = Owner.LeaveTime != default &&
                    DateTime.UtcNow.Date - Owner.LeaveTime.Date >= TimeSpan.FromDays(1);
        if (isOld)
            ResetDailyQuests(false);
    }

    /// <summary>
    /// Resets all daily quests
    /// </summary>
    /// <param name="sendPacketsIfChanged"></param>
    public void ResetDailyQuests(bool sendPacketsIfChanged)
    {
        ResetQuests(
            [
                QuestDetail.Daily, QuestDetail.DailyGroup, QuestDetail.DailyHunt,
                QuestDetail.DailyLivelihood, QuestDetail.Today
            ], sendPacketsIfChanged
        );
    }

    public void TryCompleteQuestAsLetItDone(uint questId, int selectedReward)
    {
        if (!ActiveQuests.TryGetValue(questId, out var quest))
            return; // Quest not active

        if (quest.Template.LetItDone == false)
            return; // Quest doesn't have early complete function

        if (quest.GetQuestObjectiveStatus() < QuestObjectiveStatus.CanEarlyComplete)
            return; // Quest not ready to turn in yet

        // Go to reward step
        quest.SelectedRewardIndex = selectedReward;
        quest.Step = QuestComponentKind.Reward;
        // Quests without a Reward component have no RunCurrentStep to advance past Reward,
        // so complete them immediately through GoToNextStep.
        if (!quest.QuestSteps.ContainsKey(QuestComponentKind.Reward))
            quest.GoToNextStep();
    }

    /// <summary>
    /// Needed to fix the daily flowerpot quests
    /// </summary>
    /// <param name="itemId"></param>
    /// <returns></returns>
    public List<QuestAct> GetActiveActsWithUseItem(ulong itemId)
    {
        var res = new List<QuestAct>();
        foreach (var (_, activeQuest) in ActiveQuests)
        {
            foreach (var component in activeQuest.CurrentStep.Components.Values)
            {
                foreach (var act in component.Acts)
                {
                    if (act.Template is QuestActObjItemUse questActObjItemUse)
                    {
                        if (questActObjItemUse.ItemId == itemId)
                            res.Add(act);
                    }
                }
            }
        }
        return res;
    }
}
