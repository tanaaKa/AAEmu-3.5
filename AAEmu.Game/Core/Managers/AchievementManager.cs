using AAEmu.Commons.Utils;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game.Achievement;
using AAEmu.Game.Models.Game.Achievement.Enums;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Housing;
using AAEmu.Game.Models.Game.Items.Actions;
using AAEmu.Game.Models.Game.Mails;
using AAEmu.Game.Models.Game.Skills;

using NLog;

namespace AAEmu.Game.Core.Managers;

/// <summary>
/// Keeps each character's achievements in step with the record values they watch, and tells the
/// client.
/// </summary>
/// <remarks>
/// The client sends no achievement request - the list is server-pushed - so this manager owns three
/// things: the initial list at world entry, a change packet whenever an amount moves, and a
/// completion packet when an achievement is earned.
/// <para>
/// Nothing here decides what a gameplay event is worth; events report record values
/// (<see cref="CharacterRecords.Report"/>) and this manager re-evaluates only the achievements whose
/// objectives watch that record. Completing an achievement is itself a record of kind
/// <see cref="CharRecordKind.CompleteAchievement"/>, so a completion is reported like any other and
/// the achievements built on top of it (the parent/child chains) follow on their own.
/// </para>
/// </remarks>
public class AchievementManager : Singleton<AchievementManager>
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

    /// <summary>
    /// Achievements per <c>SCAchievementsPacket</c>. The client does not accept a longer list in one
    /// packet, so a list is split into as many packets as it takes.
    /// </summary>
    public const int MaxEntriesPerPacket = 50;

    /// <summary>What one achievement's re-evaluation did, so a report can log and count it.</summary>
    public readonly record struct RefreshResult(bool AmountChanged, bool NewlyCompleted);

    /// <summary>
    /// Runs the world-entry sequence: resolve the state the engine can prove on its own, re-evaluate
    /// everything without sending, then push the list. The client opens its window from that list.
    /// </summary>
    public void OnEnterWorld(Character character)
    {
        if (character == null)
            return;

        ReportCharacterProgress(character, sendPackets: false);
        ReportMemberships(character);
        ReportStanding(character, sendPackets: false);
        ReportOwnedHouses(character);
        ReportCompletedQuests(character);
        RefreshAll(character);
        SendList(character);
    }

    /// <summary>
    /// The list to send a client: one row per achievement the character has touched, in id order.
    /// </summary>
    public List<AchievementInfo> BuildList(Character character, bool includeUntouched = false)
    {
        var list = new List<AchievementInfo>();
        if (character == null)
            return list;

        foreach (var achievement in AchievementGameData.Instance.AllAchievements)
        {
            var amount = character.Achievements.Amount(achievement.Id);
            var complete = character.Achievements.IsComplete(achievement.Id);
            if (!includeUntouched && amount == 0 && !complete)
                continue;

            list.Add(new AchievementInfo
            {
                Id = achievement.Id,
                Amount = (uint)Math.Max(0, amount),
                Complete = complete
                    ? character.Achievements.CompletedAt(achievement.Id) ?? DateTime.UtcNow
                    : default
            });
        }

        return list;
    }

    /// <summary>Sends a character their achievement list, split into packets the client accepts.</summary>
    /// <returns>How many packets were sent.</returns>
    public int SendList(Character character, bool includeUntouched = false)
    {
        if (character == null)
            return 0;

        var list = BuildList(character, includeUntouched);
        for (var offset = 0; offset < list.Count; offset += MaxEntriesPerPacket)
        {
            var count = Math.Min(MaxEntriesPerPacket, list.Count - offset);
            character.SendPacket(new SCAchievementsPacket(list.GetRange(offset, count)));
        }

        return (list.Count + MaxEntriesPerPacket - 1) / MaxEntriesPerPacket;
    }

    /// <summary>
    /// Re-evaluates every achievement against the character's records without sending anything. The
    /// entry path runs this before it pushes the list, so progress earned before records and
    /// achievements were both being saved is turned into completion and packet rows here.
    /// </summary>
    /// <returns>How many achievements completed.</returns>
    public int RefreshAll(Character character)
    {
        if (character == null)
            return 0;

        var ids = AchievementGameData.Instance.AllAchievements.Select(achievement => achievement.Id);
        return RefreshQueue(character, ids, sendPackets: false).Completed;
    }

    /// <summary>
    /// Reports a record's new value for a character and re-evaluates the achievements that watch it.
    /// </summary>
    /// <returns>How many achievements moved.</returns>
    public int Report(Character character, uint recordId, int value, bool sendPackets = true)
    {
        if (character == null || recordId == 0)
            return 0;

        var before = character.Records.Get(recordId);
        var kept = character.Records.Report(recordId, value);
        if (kept == before)
            return 0;

        return RefreshQueue(character, AchievementGameData.Instance.GetAchievementsWatchingRecord(recordId),
            sendPackets).Moved;
    }

    /// <summary>
    /// Reports the records that can be read straight off the state of the character, such as levels,
    /// money, vocations and gear.
    /// </summary>
    public int ReportCharacterProgress(Character character, bool sendPackets = true)
    {
        if (character == null)
            return 0;

        return ReportLevel(character, sendPackets)
               + ReportAbilityLevels(character, sendPackets)
               + ReportPlayTime(character, sendPackets)
               + ReportGold(character, sendPackets)
               + ReportHeirLevel(character, sendPackets)
               + ReportActabilities(character, sendPackets)
               + ReportGearScore(character, sendPackets);
    }

    /// <summary>Reports the ancestral level.</summary>
    public int ReportHeirLevel(Character character, bool sendPackets = true)
    {
        if (character == null)
            return 0;

        var moved = 0;
        foreach (var record in AchievementGameData.Instance.GetRecordsOfKind(CharRecordKind.HeirLevel))
            moved += Report(character, record.Id, character.HeirLevel, sendPackets);
        return moved;
    }

    /// <summary>Reports the points of every vocation.</summary>
    public int ReportActabilities(Character character, bool sendPackets = true)
    {
        if (character?.Actability == null)
            return 0;

        return character.Actability.Actabilities.Values.Sum(actability => ReportActability(character, actability.Id, actability.Point, sendPackets));
    }

    /// <summary>Reports the points of one vocation. The record names the vocation in <c>value1</c>.</summary>
    public int ReportActability(Character character, uint actabilityId, int points, bool sendPackets = true)
    {
        if (character == null)
            return 0;

        var moved = 0;
        foreach (var record in AchievementGameData.Instance.GetRecordsOfKindAndValue(CharRecordKind.GetActability, (int)actabilityId))
            moved += Report(character, record.Id, points, sendPackets);
        return moved;
    }

    /// <summary>
    /// Reports the gear score. The record names the score to reach in <c>value1</c> and is a flag.
    /// The score is only worked out while there is still one to reach.
    /// </summary>
    public int ReportGearScore(Character character, bool sendPackets = true)
    {
        if (character?.Records == null)
            return 0;

        var open = AchievementGameData.Instance.GetRecordsOfKind(CharRecordKind.GearScoreReached)
            .Where(record => character.Records.Get(record.Id) == 0).ToList();
        if (open.Count == 0)
            return 0;

        var score = GearScoreCalculator.Calculate(character);
        return open.Where(record => score >= record.Value1).Sum(record => Report(character, record.Id, 1, sendPackets));
    }

    /// <summary>Reports the guild and the family a character already belongs to.</summary>
    private void ReportMemberships(Character character)
    {
        if (character.Expedition != null)
            ReportEnrollment(character, CharRecordKind.EnrollGuild, sendPackets: false);
        if (character.Family > 0)
            ReportEnrollment(character, CharRecordKind.EnrollFamily, sendPackets: false);
    }

    /// <summary>Reports finished buildings that were not counted, for example because the owner was away.</summary>
    private void ReportOwnedHouses(Character character)
    {
        var houses = new Dictionary<uint, House>();
        HousingManager.Instance.GetByCharacterId(houses, character.Id);
        foreach (var designId in houses.Values.Where(house => house.CurrentStep == -1).Select(house => house.TemplateId).Distinct())
        {
            foreach (var record in AchievementGameData.Instance.GetRecordsOfKindAndValue(CharRecordKind.MakeHousing, (int)designId))
            {
                if (character.Records.Get(record.Id) == 0)
                    Report(character, record.Id, 1, sendPackets: false);
            }
        }
    }

    /// <summary>
    /// Reports quests that were finished without being counted, for example before achievements were saved.
    /// </summary>
    internal void ReportCompletedQuests(Character character)
    {
        if (character?.Quests == null || BotManager.IsBot(character))
            return;

        foreach (var record in AchievementGameData.Instance.GetRecordsOfKind(CharRecordKind.CompleteQuestType))
        {
            if (character.Records.Get(record.Id) == 0 && character.Quests.IsQuestComplete((uint)record.Value1))
                Report(character, record.Id, 1, sendPackets: false);
        }
    }

    /// <summary>
    /// Reports what the character keeps count of itself, which is jury duty, verdicts, leadership and being a pirate
    /// </summary>
    public int ReportStanding(Character character, bool sendPackets = true)
    {
        if (character == null)
            return 0;

        // Jury points are one higher than the trials because unlocking jury duty gives the first one
        return ReportTotal(character, CharRecordKind.GetJuryPoint, character.JuryPoint - 1, sendPackets)
               + ReportTotal(character, CharRecordKind.GetLeadership, character.LeadershipPoint, sendPackets)
               + ReportVerdicts(character, sendPackets)
               + ReportFaction(character, sendPackets);
    }

    private int ReportVerdicts(Character character, bool sendPackets)
    {
        var moved = 0;
        foreach (var record in AchievementGameData.Instance.GetRecordsOfKind(CharRecordKind.Judgement))
        {
            var verdicts = record.Value1 == 1 ? character.GuiltyCount + character.AcceptGuiltyCount : character.NotGuiltyCount;
            moved += Report(character, record.Id, verdicts, sendPackets);
        }

        return moved;
    }

    /// <summary>Reports the faction, the only one that is asked for is the pirates.</summary>
    public int ReportFaction(Character character, bool sendPackets = true)
    {
        if (character?.Faction == null)
            return 0;

        var moved = 0;
        foreach (var record in AchievementGameData.Instance.GetRecordsOfKindAndValue(CharRecordKind.GetFaction, (int)character.Faction.Id))
            moved += Report(character, record.Id, 1, sendPackets);
        return moved;
    }

    /// <summary>Reports leadership that was gained. Spending it does not lower the total.</summary>
    public int ReportLeadership(Character character, int gained)
    {
        if (character == null || gained <= 0)
            return 0;

        var moved = 0;
        foreach (var record in AchievementGameData.Instance.GetRecordsOfKind(CharRecordKind.GetLeadership))
            moved += Report(character, record.Id, character.Records.Get(record.Id) + gained);
        return moved;
    }

    private int ReportTotal(Character character, CharRecordKind kind, int total, bool sendPackets) =>
        AchievementGameData.Instance.GetRecordsOfKind(kind).Sum(record => Report(character, record.Id, total, sendPackets));

    /// <summary>Reports the level of a pet. The record names the pet in <c>value1</c>.</summary>
    public int ReportPetLevel(Character character, uint petTemplateId, int level)
    {
        if (character == null)
            return 0;

        return AchievementGameData.Instance.GetRecordsOfKindAndValue(CharRecordKind.PetLevel, (int)petTemplateId)
            .Sum(record => Report(character, record.Id, level));
    }

    /// <summary>
    /// Counts one event whose record names its subject in <c>value1</c>, such as an arena, a crime or a vehicle.
    /// </summary>
    public int ReportEvent(Character character, CharRecordKind kind, uint subject, int count = 1)
    {
        if (character == null || count <= 0)
            return 0;

        return AchievementGameData.Instance.GetRecordsOfKindAndValue(kind, (int)subject)
            .Sum(record => Report(character, record.Id, character.Records.Get(record.Id) + count));
    }

    /// <summary>Reports the character's accumulated online time, in whole hours.</summary>
    public int ReportPlayTime(Character character, bool sendPackets = true)
    {
        if (character == null)
            return 0;

        var hours = (int)Math.Clamp(character.OnlineTime.TotalHours, 0d, int.MaxValue);
        var moved = 0;
        foreach (var record in AchievementGameData.Instance.GetRecordsOfKind(CharRecordKind.PlayTime))
            moved += Report(character, record.Id, hours, sendPackets);
        return moved;
    }

    /// <summary>Reports the money the character carries, in gold (copper / 10000).</summary>
    public int ReportGold(Character character, bool sendPackets = true)
    {
        if (character == null)
            return 0;

        var gold = (int)Math.Clamp(character.Money / 10000, int.MinValue, int.MaxValue);
        var moved = 0;
        foreach (var record in AchievementGameData.Instance.GetRecordsOfKind(CharRecordKind.MyGold))
            moved += Report(character, record.Id, gold, sendPackets);
        return moved;
    }

    /// <summary>Reports the character's level into the records that watch it.</summary>
    public int ReportLevel(Character character, bool sendPackets = true)
    {
        if (character == null)
            return 0;

        var moved = 0;
        foreach (var record in AchievementGameData.Instance.GetRecordsOfKind(CharRecordKind.CharLevel))
            moved += Report(character, record.Id, character.Level, sendPackets);

        return moved;
    }

    /// <summary>Reports each ability's level. An ability-level record names its ability in value1.</summary>
    public int ReportAbilityLevels(Character character, bool sendPackets = true)
    {
        if (character?.Abilities == null)
            return 0;

        var moved = 0;
        foreach (var record in AchievementGameData.Instance.GetRecordsOfKind(CharRecordKind.AbilityLevel))
        {
            if (record.Value1 < 0 || record.Value1 > byte.MaxValue)
                continue;

            var level = character.Abilities.GetAbilityLevel((AbilityType)record.Value1);
            moved += Report(character, record.Id, level, sendPackets);
        }

        // These records name the kind in the first value and the ability in the second
        foreach (var record in AchievementGameData.Instance.GetRecordsOfKind(CharRecordKind.HighAbilityLevel))
        {
            var ability = (AbilityType)record.Value2;
            if (character.Abilities.IsHighAbilityActive(record.Value1, ability))
                moved += Report(character, record.Id, character.Abilities.GetAbilityLevel(ability), sendPackets);
        }

        return moved;
    }

    /// <summary>
    /// Reports a finished quest: the unique-completion record (kind <c>CompleteQuestType</c>) and
    /// the per-category count (kind <c>CompleteQuestCategory</c>, recomputed so repeatable quests
    /// cannot count twice).
    /// </summary>
    public int ReportQuestCompleted(Character character, uint questId, bool sendPackets = true)
    {
        if (character == null || questId == 0)
            return 0;

        var moved = 0;
        foreach (var record in AchievementGameData.Instance.GetRecordsOfKindAndValue(
                     CharRecordKind.CompleteQuestType, (int)questId))
            moved += Report(character, record.Id, character.Records.Get(record.Id) + 1, sendPackets);

        var categoryId = QuestManager.Instance.GetTemplate(questId)?.CategoryId ?? 0;
        if (categoryId != 0)
        {
            var completedInCategory = character.Quests.CountCompletedQuestsInCategory(categoryId);
            foreach (var record in AchievementGameData.Instance.GetRecordsOfKindAndValue(
                         CharRecordKind.CompleteQuestCategory, (int)categoryId))
                moved += Report(character, record.Id, completedInCategory, sendPackets);
        }

        return moved;
    }

    /// <summary>
    /// Reports a kill to every looting-eligible player. A record names the NPC in <c>value1</c>
    /// and an optional party-member level cap in <c>value2</c>.
    /// </summary>
    public int ReportNpcKill(IReadOnlyCollection<Character> players, uint npcTemplateId, bool sendPackets = true)
    {
        if (players == null || players.Count == 0 || npcTemplateId == 0)
            return 0;

        var lowestLevel = players.Min(player => player.Level);
        var records = AchievementGameData.Instance.GetRecordsOfKindAndValue(
            CharRecordKind.KillNpc, (int)npcTemplateId);
        var moved = 0;
        foreach (var player in players)
        {
            foreach (var record in records)
            {
                if (record.Value2 > 0 && lowestLevel > record.Value2)
                    continue;

                moved += Report(player, record.Id, player.Records.Get(record.Id) + 1, sendPackets);
            }
        }

        return moved;
    }

    [ThreadStatic]
    private static bool s_reportingItemAcquisition;

    /// <summary>
    /// Reports an item acquisition. Guarded against the achievement reward path: paying an item
    /// reward acquires an item and would otherwise re-enter this method.
    /// </summary>
    public int ReportItemAcquired(Character character, uint templateId, int grade, int count, bool sendPackets = true)
    {
        if (character == null || templateId == 0 || count <= 0 || s_reportingItemAcquisition)
            return 0;

        s_reportingItemAcquisition = true;
        try
        {
            var moved = 0;
            foreach (var record in AchievementGameData.Instance.GetRecordsOfKindAndValue(
                         CharRecordKind.GetItemType, (int)templateId))
            {
                // Zero stands for any grade, some of these items only exist in a higher one
                if (record.Value2 > 0 && record.Value2 != grade)
                    continue;

                moved += Report(character, record.Id, character.Records.Get(record.Id) + count, sendPackets);
            }

            return moved;
        }
        finally
        {
            s_reportingItemAcquisition = false;
        }
    }

    /// <summary>
    /// Reports an item that was raised to a higher grade. Goals that ask for a certain grade count it like a new item.
    /// </summary>
    public int ReportItemGradeRaised(Character character, uint templateId, int previousGrade, int grade, bool sendPackets = true)
    {
        if (character == null)
            return 0;

        var moved = 0;
        foreach (var record in AchievementGameData.Instance.GetRecordsOfKindAndValue(CharRecordKind.GetItemType, (int)templateId))
        {
            if (record.Value2 > 0 && record.Value2 > previousGrade && record.Value2 <= grade)
                moved += Report(character, record.Id, character.Records.Get(record.Id) + 1, sendPackets);
        }

        return moved;
    }

    /// <summary>Reports one completed, non-cancelled skill cast.</summary>
    public int ReportSkillUsed(Character character, uint skillId, bool sendPackets = true)
    {
        if (character == null || skillId == 0)
            return 0;

        var moved = 0;
        foreach (var record in AchievementGameData.Instance.GetRecordsOfKindAndValue(
                     CharRecordKind.UseSkill, (int)skillId))
            moved += Report(character, record.Id, character.Records.Get(record.Id) + 1, sendPackets);

        return moved;
    }

    /// <summary>Reports labor consumed by any activity.</summary>
    public int ReportLaborSpent(Character character, int amount, bool sendPackets = true)
    {
        if (character == null || amount <= 0)
            return 0;

        var moved = 0;
        foreach (var record in AchievementGameData.Instance.GetRecordsOfKind(CharRecordKind.SpendLabor))
            moved += Report(character, record.Id, character.Records.Get(record.Id) + amount, sendPackets);
        return moved;
    }

    /// <summary>
    /// Reports a regrade: success counts the resulting grade (kind <c>EnchantItem</c>), anything
    /// else counts as a failure (kind <c>EnchantFailure</c>).
    /// </summary>
    public int ReportEnchant(Character character, int resultingGrade, bool success, bool sendPackets = true)
    {
        if (character == null)
            return 0;

        var moved = 0;
        if (success)
        {
            foreach (var record in AchievementGameData.Instance.GetRecordsOfKindAndValue(
                         CharRecordKind.EnchantItem, resultingGrade))
                moved += Report(character, record.Id, character.Records.Get(record.Id) + 1, sendPackets);
        }
        else
        {
            foreach (var record in AchievementGameData.Instance.GetRecordsOfKind(CharRecordKind.EnchantFailure))
                moved += Report(character, record.Id, character.Records.Get(record.Id) + 1, sendPackets);
        }

        return moved;
    }

    /// <summary>Reports a crafted product: the item type and the implementation/grade pair.</summary>
    public int ReportCrafted(Character character, uint itemId, int grade, int count, bool sendPackets = true)
    {
        if (character == null || itemId == 0 || count <= 0)
            return 0;

        var moved = 0;
        foreach (var record in AchievementGameData.Instance.GetRecordsOfKindAndValue(
                     CharRecordKind.MakeItemType, (int)itemId))
        {
            if (record.Value2 > 0 && record.Value2 != grade)
                continue;

            moved += Report(character, record.Id, character.Records.Get(record.Id) + count, sendPackets);
        }

        var itemTemplate = ItemManager.Instance.GetTemplate(itemId);
        var implId = itemTemplate == null ? 0 : (int)itemTemplate.ImplId;
        if (implId != 0)
        {
            foreach (var record in AchievementGameData.Instance.GetRecordsOfKindAndValue(
                         CharRecordKind.MakeItemImpl, implId))
            {
                if (record.Value2 >= 0 && record.Value2 != grade)
                    continue;

                moved += Report(character, record.Id, character.Records.Get(record.Id) + count, sendPackets);
            }
        }

        return moved;
    }

    /// <summary>Reports one successful item use.</summary>
    public int ReportItemUsed(Character character, uint itemId, bool sendPackets = true)
    {
        if (character == null || itemId == 0)
            return 0;

        var moved = 0;
        foreach (var record in AchievementGameData.Instance.GetRecordsOfKindAndValue(
                     CharRecordKind.UseItem, (int)itemId))
            moved += Report(character, record.Id, character.Records.Get(record.Id) + 1, sendPackets);
        return moved;
    }

    /// <summary>Reports a change of one of the three skillsets.</summary>
    public int ReportAbilityChanged(Character character, bool sendPackets = true) =>
        ReportCounter(character, CharRecordKind.AbilityChange, sendPackets);

    /// <summary>Reports a won auction lot (kind <c>AuctionBuy</c>).</summary>
    public int ReportAuctionBought(Character character, bool sendPackets = true) =>
        ReportCounter(character, CharRecordKind.AuctionBuy, sendPackets);

    /// <summary>Reports a lot sold to a buyer (kind <c>AuctionSold</c>).</summary>
    public int ReportAuctionSold(Character character, bool sendPackets = true) =>
        ReportCounter(character, CharRecordKind.AuctionSold, sendPackets);

    /// <summary>Reports a duel victory (kind <c>WinDuel</c>).</summary>
    public int ReportDuelWon(Character character, bool sendPackets = true) =>
        ReportCounter(character, CharRecordKind.WinDuel, sendPackets);

    /// <summary>
    /// Reports joining a party, raid, family or expedition. The record is a state flag (1), not a
    /// counter, so repeated joins do not inflate it.
    /// </summary>
    public int ReportEnrollment(Character character, CharRecordKind kind, bool sendPackets = true)
    {
        if (character == null)
            return 0;

        var moved = 0;
        foreach (var record in AchievementGameData.Instance.GetRecordsOfKind(kind))
            moved += Report(character, record.Id, 1, sendPackets);
        return moved;
    }

    /// <summary>Reports vocation/living points gained together with their context.</summary>
    public int ReportLivingPoints(Character character, int amount, bool sendPackets = true)
    {
        if (character == null || amount <= 0)
            return 0;

        var moved = 0;
        foreach (var record in AchievementGameData.Instance.GetRecordsOfKind(CharRecordKind.GetLifePoint))
            moved += Report(character, record.Id, character.Records.Get(record.Id) + amount, sendPackets);
        return moved;
    }

    private int ReportCounter(Character character, CharRecordKind kind, bool sendPackets)
    {
        if (character == null)
            return 0;

        var moved = 0;
        foreach (var record in AchievementGameData.Instance.GetRecordsOfKind(kind))
            moved += Report(character, record.Id, character.Records.Get(record.Id) + 1, sendPackets);
        return moved;
    }

    /// <summary>
    /// Reports a PvP death: the record names a zone group in <c>value1</c> (0 = any zone).
    /// </summary>
    public int ReportDeathByPvp(Character victim, uint zoneGroupId, bool sendPackets = true) =>
        ReportDeath(CharRecordKind.DeadByPvp, victim, zoneGroupId, sendPackets);

    /// <summary>Reports an NPC death: the record names a zone group in <c>value1</c> (0 = any).</summary>
    public int ReportDeathByNpc(Character victim, uint zoneGroupId, bool sendPackets = true) =>
        ReportDeath(CharRecordKind.DeadByNpc, victim, zoneGroupId, sendPackets);

    private int ReportDeath(CharRecordKind kind, Character victim, uint zoneGroupId, bool sendPackets)
    {
        if (victim == null)
            return 0;

        var moved = 0;
        foreach (var record in AchievementGameData.Instance.GetRecordsOfKind(kind))
        {
            if (record.Value1 != 0 && record.Value1 != (int)zoneGroupId)
                continue;

            moved += Report(victim, record.Id, victim.Records.Get(record.Id) + 1, sendPackets);
        }

        return moved;
    }

    /// <summary>Reports the killer of a wanted victim (kind <c>KillWanted</c>).</summary>
    public int ReportKillWanted(Character killer, bool sendPackets = true) =>
        ReportCounter(killer, CharRecordKind.KillWanted, sendPackets);

    /// <summary>Reports repaired equipment pieces (kind <c>ItemFix</c>).</summary>
    public int ReportItemFixed(Character character, int count, bool sendPackets = true)
    {
        if (character == null || count <= 0)
            return 0;

        var moved = 0;
        foreach (var record in AchievementGameData.Instance.GetRecordsOfKind(CharRecordKind.ItemFix))
            moved += Report(character, record.Id, character.Records.Get(record.Id) + count, sendPackets);
        return moved;
    }

    /// <summary>Reports a finished house construction (kind <c>MakeHousing</c>, value1 = design id).</summary>
    public int ReportHousingBuilt(Character character, uint housingDesignId, bool sendPackets = true)
    {
        if (character == null || housingDesignId == 0)
            return 0;

        var moved = 0;
        foreach (var record in AchievementGameData.Instance.GetRecordsOfKindAndValue(
                     CharRecordKind.MakeHousing, (int)housingDesignId))
            moved += Report(character, record.Id, character.Records.Get(record.Id) + 1, sendPackets);
        return moved;
    }

    /// <summary>Reports a remodeled house (kind <c>RebuildHousing</c>, value1 = the new design id).</summary>
    public int ReportHousingRebuilt(Character character, uint housingDesignId, bool sendPackets = true)
    {
        if (character == null || housingDesignId == 0)
            return 0;

        var moved = 0;
        foreach (var record in AchievementGameData.Instance.GetRecordsOfKindAndValue(
                     CharRecordKind.RebuildHousing, (int)housingDesignId))
            moved += Report(character, record.Id, character.Records.Get(record.Id) + 1, sendPackets);
        return moved;
    }

    /// <summary>
    /// Reports honor gained in a conflict zone. Only the zone-conflict records (<c>value1 = 0</c>)
    /// match; a record may name a zone group in <c>value2</c> (0 = any zone).
    /// </summary>
    public int ReportHonorGained(Character character, int amount, uint zoneGroupId, bool sendPackets = true)
    {
        if (character == null || amount <= 0)
            return 0;

        var moved = 0;
        foreach (var record in AchievementGameData.Instance.GetRecordsOfKind(CharRecordKind.GetHonorPoint))
        {
            if (record.Value1 != 0)
                continue;
            if (record.Value2 != 0 && record.Value2 != (int)zoneGroupId)
                continue;

            moved += Report(character, record.Id, character.Records.Get(record.Id) + amount, sendPackets);
        }

        return moved;
    }

    /// <summary>Reports a completed specialty (trade pack) sale.</summary>
    public int ReportSpecialtySold(Character character, uint packItemId, uint destinationNpcId,
        bool sendPackets = true)
    {
        if (character == null || packItemId == 0)
            return 0;

        var moved = 0;
        foreach (var record in AchievementGameData.Instance.GetRecordsOfKindAndValue(
                     CharRecordKind.SellItem, (int)packItemId))
        {
            if (record.Value2 != 0 && record.Value2 != (int)destinationNpcId)
                continue;

            moved += Report(character, record.Id, character.Records.Get(record.Id) + 1, sendPackets);
        }

        return moved;
    }

    /// <summary>Reports an emotion expressed at an NPC (record names NPC and emotion).</summary>
    public int ReportNpcEmotion(Character character, uint npcTemplateId, uint emotionId,
        bool sendPackets = true)
    {
        if (character == null || npcTemplateId == 0 || emotionId == 0)
            return 0;

        var moved = 0;
        foreach (var record in AchievementGameData.Instance.GetRecordsOfKindAndValue(
                     CharRecordKind.NpcEmotion, (int)npcTemplateId))
        {
            if (record.Value2 != 0 && record.Value2 != (int)emotionId)
                continue;

            moved += Report(character, record.Id, character.Records.Get(record.Id) + 1, sendPackets);
        }

        return moved;
    }

    /// <summary>Re-evaluates one achievement, storing what it found and telling the client about it.</summary>
    public RefreshResult Refresh(Character character, uint achievementId, bool sendPackets = true)
    {
        if (character == null)
            return default;

        var achievement = AchievementGameData.Instance.GetAchievement(achievementId);
        if (achievement == null)
            return default;

        var evaluation = Evaluate(character, achievement);
        var amountChanged = false;

        if (evaluation.Progress != character.Achievements.Amount(achievementId))
        {
            character.Achievements.SetAmount(achievementId, evaluation.Progress);
            amountChanged = true;
            if (sendPackets)
                character.SendPacket(new SCAchievementChangedPacket(achievementId, evaluation.Progress));
        }

        // Objectives can be full while a prerequisite is still missing; progress is stored,
        // completion waits.
        if (evaluation.Complete &&
            !AchievementRules.PrerequisitesMet(
                AchievementGameData.Instance.GetPrerequisites(achievementId),
                character.Achievements.IsComplete))
            evaluation = evaluation with { Complete = false };

        // Completion only ever happens here, and only if the rules say the target was reached. An
        // achievement that is already complete keeps the time it was first earned, and the reward
        // that came with it.
        if (!evaluation.Complete || !character.Achievements.Complete(achievementId, DateTime.UtcNow))
            return new RefreshResult(amountChanged, false);

        if (sendPackets)
            character.SendPacket(new SCAchievementCompletedPacket(achievementId));

        PayReward(character, achievement);

        Logger.Log(BotManager.IsBot(character) ? LogLevel.Debug : LogLevel.Info,
            "Achievement: {0} completed '{1}' ({2})", character.Name, achievement.Name, achievementId);
        return new RefreshResult(amountChanged, true);
    }

    /// <summary>
    /// Hands over what an achievement is worth: its item, to the bag or by mail. Called once per
    /// character per achievement, because completion is one-way.
    /// </summary>
    /// <returns>Whether anything was paid.</returns>
    public bool PayReward(Character character, Achievements achievement)
    {
        if (character == null || achievement == null)
            return false;

        var reward = AchievementRewardRules.RewardOf(achievement);
        if (!reward.HasItem)
            return false;

        if (!TryPayItem(character, achievement, reward, out var byMail))
        {
            Logger.Warn("Achievement: {0} could not be paid item {1}x{2} for '{3}' ({4})",
                character.Name, reward.ItemCount, reward.ItemId, achievement.Name, achievement.Id);
            return false;
        }

        character.SendPacket(new SCAchievementItemSentPacket(achievement.Id, byMail));
        Logger.Log(BotManager.IsBot(character) ? LogLevel.Debug : LogLevel.Info,
            "Achievement: {0} paid {1}x{2} for '{3}' ({4}){5}",
            character.Name, reward.ItemCount, reward.ItemId, achievement.Name, achievement.Id,
            byMail ? " by mail" : "");
        return true;
    }

    /// <summary>
    /// The task type a reward item is put in the bag under. The neutral type publishes nothing to the
    /// client, so the item would arrive server-side and never appear in the player's bag.
    /// </summary>
    private const ItemTaskType RewardItemTask = ItemTaskType.SkillEffectGainItem;

    private static bool TryPayItem(Character character, Achievements achievement, AchievementReward reward,
        out bool byMail)
    {
        byMail = false;
        var bag = character.Inventory?.Bag;
        if (bag == null)
            return false;

        if (!AchievementRewardRules.GoesToMail(bag.SpaceLeftForItem(reward.ItemId), reward.ItemCount))
        {
            if (bag.AcquireDefaultItem(RewardItemTask, reward.ItemId, reward.ItemCount))
                return true;
        }

        // An achievement pays only once, so an item the bag refuses waits in the mailbox instead of being lost
        byMail = true;
        return TryMailItem(character, achievement, reward);
    }

    private static bool TryMailItem(Character character, Achievements achievement, AchievementReward reward)
    {
        var attachments = character.Inventory?.MailAttachments;
        if (attachments == null)
            return false;

        var name = LocalizationManager.Instance.Get("achievements", "name", achievement.Id, achievement.Name);
        var mail = new BaseMail
        {
            MailType = MailType.Promotion,
            Title = AchievementRewardRules.OverflowMailTitle(name),
            ReceiverName = character.Name
        };
        mail.Header.SenderName = AchievementRewardRules.OverflowMailSender;
        mail.Header.ReceiverId = character.Id;
        mail.Body.Text = AchievementRewardRules.OverflowMailBody(name);
        mail.Body.SendDate = DateTime.UtcNow;
        mail.Body.RecvDate = DateTime.UtcNow;

        return mail.SendWithItem(attachments, reward.ItemId, reward.ItemCount);
    }

    /// <summary>
    /// Completes an achievement outright — the GM path, and what completing by hand has to do to keep
    /// the dependent achievements honest.
    /// </summary>
    /// <returns>True when this call was the one that completed it.</returns>
    public bool Complete(Character character, uint achievementId)
    {
        if (character == null || !AchievementGameData.Instance.HasAchievement(achievementId))
            return false;

        if (!character.Achievements.Complete(achievementId, DateTime.UtcNow))
            return false;

        character.SendPacket(new SCAchievementCompletedPacket(achievementId));
        PayReward(character, AchievementGameData.Instance.GetAchievement(achievementId));

        // The records it counts into. Prerequisites are a gate on Refresh, not a credit from this
        // force.
        foreach (var recordId in CompletionRecords(achievementId))
            Report(character, recordId, 1);

        // Gated rows do not watch this completion record, so they are refreshed by name.
        RefreshQueue(character, AchievementGameData.Instance.GetGatedByPrerequisite(achievementId),
            sendPackets: true);

        return true;
    }

    /// <summary>
    /// Forgets an achievement — its progress and the records its objectives are read from — and tells
    /// the client to drop it.
    /// </summary>
    public bool Reset(Character character, uint achievementId)
    {
        if (character == null || !AchievementGameData.Instance.HasAchievement(achievementId))
            return false;

        foreach (var objective in AchievementGameData.Instance.GetObjectives(achievementId))
        {
            var completedId = AchievementGameData.Instance.GetAchievementForCompletionRecord(objective.RecordId);
            if (completedId != 0 && character.Achievements.IsComplete(completedId))
                continue;

            character.Records.Clear(objective.RecordId);
        }

        character.Achievements.Reset(achievementId);
        character.SendPacket(new SCAchievementResetedPacket(achievementId, 0));
        return true;
    }

    /// <summary>Sets a record and lets the achievements watching it follow, for the GM surface.</summary>
    public int SetRecord(Character character, uint recordId, int value)
    {
        if (character == null || AchievementGameData.Instance.GetRecord(recordId) == null)
            return 0;

        character.Records.Set(recordId, value);
        return RefreshQueue(character, AchievementGameData.Instance.GetAchievementsWatchingRecord(recordId),
            sendPackets: true).Moved;
    }

    /// <summary>
    /// Re-evaluates a set of achievements and everything their completions lead to.
    /// </summary>
    /// <remarks>
    /// A completion is itself a record that other achievements watch (the parent/child chains), so
    /// this is a queue rather than one pass. A watcher that was already passed over earlier in the
    /// pass is looked at again when a completion it watches lands: the content is not ordered by id.
    /// </remarks>
    private (int Moved, int Completed) RefreshQueue(Character character, IEnumerable<uint> achievementIds,
        bool sendPackets)
    {
        var pending = new Queue<uint>(achievementIds);
        var visited = new HashSet<uint>();
        var moved = 0;
        var completed = 0;

        while (pending.Count > 0)
        {
            var achievementId = pending.Dequeue();
            if (!visited.Add(achievementId))
                continue;

            var result = Refresh(character, achievementId, sendPackets);
            if (result.AmountChanged || result.NewlyCompleted)
                moved++;
            if (!result.NewlyCompleted)
                continue;

            completed++;

            // A completion is a record of its own, and the achievements built on it follow through
            // the same queue.
            foreach (var recordId in CompletionRecords(achievementId))
            {
                character.Records.Report(recordId, 1);
                foreach (var watcher in AchievementGameData.Instance.GetAchievementsWatchingRecord(recordId))
                {
                    visited.Remove(watcher);
                    pending.Enqueue(watcher);
                }
            }

            foreach (var gatedId in AchievementGameData.Instance.GetGatedByPrerequisite(achievementId))
            {
                visited.Remove(gatedId);
                pending.Enqueue(gatedId);
            }
        }

        return (moved, completed);
    }

    /// <summary>The record an achievement's completion counts into, or nothing when the content has none.</summary>
    private static IEnumerable<uint> CompletionRecords(uint achievementId)
    {
        var completionRecord = AchievementGameData.Instance.GetCompletionRecord(achievementId);
        if (completionRecord != 0)
            yield return completionRecord;
    }

    private static AchievementEvaluation Evaluate(Character character, Achievements achievement)
    {
        var objectives = AchievementGameData.Instance.GetObjectives(achievement.Id);
        var rules = new List<AchievementObjective>(objectives.Count);
        foreach (var objective in objectives)
            rules.Add(new AchievementObjective(objective.Id, objective.RecordId));

        // complete_num is a count of objectives or a total of their values (see AchievementRules).
        var required = (int)Math.Min(achievement.CompleteNum, int.MaxValue);
        return AchievementRules.Evaluate(required, achievement.CompleteOr, rules, character.Records.Get);
    }
}
