using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.Id;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.DoodadObj;
using AAEmu.Game.Models.Game.Items.Actions;
using AAEmu.Game.Models.Game.Items.Loots;
using AAEmu.Game.Models.Game.Items.Templates;
using AAEmu.Game.Models.Game.NPChar;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Team;
using AAEmu.Game.Models.Game.Units;
using NLog;

namespace AAEmu.Game.Models.Game.Items.Containers;

/// <summary>
/// Unlike other item containers this one is not an actual ItemContainer
/// </summary>
public class LootingContainer(IBaseUnit owner)
{
    // ReSharper disable once FieldCanBeMadeReadOnly.Local
    // ReSharper disable once InconsistentNaming
    private static Logger Logger = LogManager.GetCurrentClassLogger();

    // Kill switch: AAEMU_LOOT_DICE_RULES=0 restores the old 1..99 roll and its winner selection.
    private static readonly bool UseDiceRules = Environment.GetEnvironmentVariable("AAEMU_LOOT_DICE_RULES") != "0";

    // TODO: Make loot range and timing settings configurable
    /// <summary>
    /// Maximum range from owner to be permitted to loot (don't allow looting by far away people)
    /// </summary>
    public const float MaxLootingRange = 200f;

    /// <summary>
    /// Time before loot goes to public in seconds
    /// </summary>
    private const float MakeLootPublicTime = 180f;

    /// <summary>
    /// When loot has been generated, extend the despawn timer by this amount (in seconds)
    /// </summary>
    public const float LootDespawnExtensionTime = 300f;

    /// <summary>
    /// Minimum time that a corpse should remain after it has been looted for all items (if it had items)
    /// </summary>
    private const float PostLootMinimumDespawnTime = 2f;

    /// <summary>
    /// Unit this looting container is attached to
    /// </summary>
    private IBaseUnit LootOwner { get; } = owner;
    private LootOwnerType LootOwnerType { get; set; } = LootOwnerType.None;

    /// <summary>
    /// Unit that dealt the killing blow
    /// </summary>
    private IBaseUnit Killer { get; set; }

    private Team.Team KillerTeam { get; set; }
    private LootingRule TeamLootingRule { get; set; }

    /// <summary>
    /// Time this loot was generated
    /// </summary>
    private DateTime CreationTime { get; set; } = DateTime.MinValue;

    /// <summary>
    /// List of item entries (itemIndex, LootItemEntry)
    /// </summary>
    public Dictionary<ushort, LootingContainerItemEntry> Items { get; } = [];
    private object ItemsLock { get; } = new();
    private bool AlreadyGenerated { get; set; }
    private HashSet<Character> EligiblePlayers { get; } = [];
    private HashSet<Character> OpenedBy { get; } = [];

    /// <summary>
    /// Generate appropriate loot
    /// </summary>
    /// <param name="killer"></param>
    public void GenerateLoot(IBaseUnit killer)
    {
        // Do not allow multiple generations of loot 
        lock (ItemsLock)
        {
            if (AlreadyGenerated)
                return;
            AlreadyGenerated = true;
        }

        // Initialize some things
        LootOwnerType = LootOwner switch
        {
            Npc => LootOwnerType.Npc,
            Doodad => LootOwnerType.Doodad,
            _ => LootOwnerType.None
        };
        Killer = killer;
        CreationTime = DateTime.UtcNow;
        lock (ItemsLock)
        {
            Items.Clear();
        }

        // NPC Loot handling
        if (LootOwnerType == LootOwnerType.Npc && LootOwner is Npc npc)
        {
            // Get drop list for this NPC
            var lootPackDroppingNpcs = ItemManager.Instance.GetLootPackIdByNpcId(npc.TemplateId);
            if (lootPackDroppingNpcs.Count <= 0)
            {
                return;
            }

            // Calculate loot rates
            var lootDropRate = 1f;
            var lootGoldRate = 1f;

            // Check all people with a claim on the NPC
            EligiblePlayers.Clear();
            KillerTeam = TeamManager.Instance.GetActiveTeam(npc.CharacterTagging.TagTeam);
            TeamLootingRule = KillerTeam?.LootingRule.Clone() ?? new LootingRule
            {
                LootMethod = LootingRuleMethod.FreeForAll,
            };

            if (npc.CharacterTagging.TagTeam != 0)
            {
                // A team has tagging rights
                if (KillerTeam != null)
                {
                    foreach (var member in KillerTeam.Members)
                    {
                        if (member == null || member.Character == null)
                            continue;

                        //if (member.HasGoneRoundRobin)
                        //    continue;

                        if (member.Character.GetDistanceTo(npc) <= MaxLootingRange)
                        {
                            //This player is in range of the mob and in a group with tagging rights.
                            EligiblePlayers.Add(member.Character);
                        }
                    }
                }
                else if (npc.CharacterTagging.Tagger != null)
                {
                    // If a team tag, but no valid team found then use the tagger
                    EligiblePlayers.Add(npc.CharacterTagging.Tagger);
                }
            }
            else if (npc.CharacterTagging.Tagger != null)
            {
                // Set to FreeForAll when only the tagger has rights
                TeamLootingRule = new LootingRule
                {
                    LootMethod = LootingRuleMethod.FreeForAll,
                    MinimumGrade = 0,
                    LootMaster = (Killer as Character)?.Id ?? 0
                };
                // A player has tag rights
                EligiblePlayers.Add(npc.CharacterTagging.Tagger);
            }

            // Calculate required drop-rate multipliers
            if (EligiblePlayers.Count > 0)
            {
                var maxDropRateMul = -100f;
                var maxLootGoldMul = -100f;

                foreach (var pl in EligiblePlayers)
                {
                    var aggroDropMul = (100f + pl.DropRateMul) / 100f;
                    var aggroGoldMul = (100f + pl.LootGoldMul) / 100f;
                    if (aggroDropMul > maxDropRateMul)
                        maxDropRateMul = aggroDropMul;
                    if (aggroGoldMul > maxLootGoldMul)
                        maxLootGoldMul = aggroGoldMul;

                }

                lootDropRate = maxDropRateMul;
                lootGoldRate = maxLootGoldMul;
            }
            else if (killer is Character player)
            {
                // If no eligible players defined, then try to use the killer's loot rates and mark it as the sole valid option
                lootDropRate *= (100f + player.DropRateMul) / 100f;
                lootGoldRate *= (100f + player.LootGoldMul) / 100f;
                Logger.Info($"Unit killed without aggro: {npc.ObjId} ({npc.TemplateId}) by {player.Name}");
                EligiblePlayers.Add(player);
            }

            // Base ID used for identifying the loot
            // var baseId = ((ulong)LootOwner.ObjId << 32) + ((ulong)LootOwnerType << 16) + 1;

            // Generate the actual loot
            List<(uint itemId, int count, byte grade, uint lootGroupOrigin)> lootPackResults = [];
            foreach (var lootPackDropping in lootPackDroppingNpcs)
            {
                var lootPack = LootGameData.Instance.GetPack(lootPackDropping.LootPackId);
                if (lootPack == null)
                    continue;
                lootPackResults.AddRange(lootPack.GeneratePackNewV2(lootDropRate, lootGoldRate, killer as Character, ActabilityType.None, looters: EligiblePlayers));
                // var items = lootPack.GenerateNpcPackItems(ref baseId, killer, lootDropRate, lootGoldRate);
                // RegisterItems(items);
            }

            // New Loot, i guess both loops can be optimzed....
            var groups = lootPackResults.GroupBy(x => x.lootGroupOrigin).Select(x => x.Key).ToList();
            foreach (var group in groups)
            {
                var selectByGroup = lootPackResults.Where(x => x.lootGroupOrigin == group).ToList();
                if (selectByGroup.Count > 0)
                {
                    var resultsToAdd = new List<Item>();
                    foreach (var singleItemInGroup in selectByGroup)
                    {
                        var item = ItemManager.Instance.Create(singleItemInGroup.itemId, singleItemInGroup.count, singleItemInGroup.grade, false);
                        if (item == null)
                        {
                            Logger.Warn($"GenerateLoot: item template {singleItemInGroup.itemId} not found for NPC {npc.TemplateId}; skipping loot entry");
                            continue;
                        }
                        resultsToAdd.Add(item);
                    }
                    if (resultsToAdd.Count > 0)
                        RegisterItems(resultsToAdd);
                }
            }

            if (Items.Count <= 0)
            {
                return;
            }

            UpdateLootState();
        }
        else
        if (LootOwnerType == LootOwnerType.Doodad && LootOwner is Doodad doodad)
        {
            // TODO: LootOwnerType.Doodad
            Logger.Warn($"Not yet implemented for doodads, LootOwner: {LootOwnerType}:{doodad.ObjId}");
        }
        else if (LootOwnerType != LootOwnerType.None)
        {
            // TODO: Either loot generated for a not supported type or it no longer exists 
            Logger.Warn($"Unsupported LootOwner: {LootOwnerType}:{LootOwner.ObjId}");
        }
    }

    /// <summary>
    /// Add generated loot to the loot container
    /// </summary>
    /// <param name="items">Loot</param>
    private void RegisterItems(List<Item> items)
    {
        lock (ItemsLock)
        {
            foreach (var item in items)
            {
                if (item == null)
                    continue;
                var newItem = new LootingContainerItemEntry
                {
                    Owner = this,
                    Item = item,
                    ItemIndex = (ushort)(Items.Count + 1),
                    HighestRoller = 0
                };
                // Update ItemId to what is expected to be used
                // Note that the actual Item.Id needs to be updated upon actual looting
                newItem.Item.Id = ((ulong)LootOwner.ObjId << 32) + ((ulong)LootOwnerType << 16) + newItem.ItemIndex;

                // Add the actual entry
                Items.Add(newItem.ItemIndex, newItem);
            }
        }
    }

    /// <summary>
    /// What is in the bag right now, other players may take from it meanwhile
    /// </summary>
    public LootingContainerItemEntry[] GetEntries()
    {
        lock (ItemsLock)
        {
            return Items.Values.ToArray();
        }
    }

    /// <summary>
    /// Sends the SCLootableStatePacket to all involved players and updates despawn times if needed
    /// </summary>
    private void UpdateLootState()
    {
        foreach (var player in EligiblePlayers)
            player.SendPacket(new SCLootableStatePacket(LootOwnerType, LootOwner.ObjId, HasAnythingFor(player)));
        // If no items left, then reduce the despawn timer if needed
        if (Items.Count <= 0)
        {
            var minimumDespawnTime = CreationTime;
            switch (LootOwnerType)
            {
                case LootOwnerType.Npc:
                    if (LootOwner is Npc npc)
                    {
                        if (npc.Spawner != null)
                            minimumDespawnTime = CreationTime.AddSeconds(npc.Spawner.DespawnTime);
                        if (minimumDespawnTime < DateTime.UtcNow)
                            minimumDespawnTime = DateTime.UtcNow.AddSeconds(PostLootMinimumDespawnTime);
                        npc.Despawn = minimumDespawnTime;
                    }
                    break;
                default:
                    Logger.Warn($"UpdateLootState, Unsupported LootOwnerType: {LootOwnerType} after looting");
                    break;
            }
        }
    }

    /// <summary>
    /// Player opens the loot bag
    /// </summary>
    /// <param name="player">Player opening the loot container</param>
    /// <param name="object2">unused</param>
    /// <param name="lootAll">True when the player opened the loot using (G) to loot all</param>
    public void OpenBag(Character player, BaseUnit object2, bool lootAll)
    {
        lock (ItemsLock)
        {
            OpenBagLocked(player, lootAll);
        }
    }

    private void OpenBagLocked(Character player, bool lootAll)
    {
        OpenedBy.Add(player);

        // If LootAll is set, try to loot all items immediately
        if (lootAll)
        {
            // Try to loot all items, those that are gone are removed by that
            foreach (var (itemIndex, itemEntry) in Items.Where(entry => IsFor(player, entry.Value)).ToArray())
                TryTakeLoot(player, itemIndex, itemEntry, true);
        }

        // Send packet update of remaining items, or loot state if all has been looted already
        // if (Items.Count <= 0)
        // {
        //     UpdateLootState();
        // }
        // else
        if (Items.Count > 0)
        {
            foreach (var reader in OpenedBy)
            {
                var remainingItems = Items.Values.Where(entry => IsFor(reader, entry)).Select(entry => entry.Item).ToList();
                if (remainingItems.Count > 0)
                    reader.SendPacket(new SCLootBagDataPacket(remainingItems, lootAll));
            }

            HideWhenEmptyFor(player);
        }
    }

    private static bool HasQuestFor(Character player, Item item) =>
        item.Template.LootQuestId == 0 || player.Quests?.HasQuest(item.Template.LootQuestId) == true;

    /// <summary>
    /// False for the quest item of somebody else and for an item of which the player already has their own copy
    /// </summary>
    private static bool IsFor(Character player, LootingContainerItemEntry itemEntry) =>
        HasQuestFor(player, itemEntry.Item) && !itemEntry.TakenBy.Contains(player.Id);

    private bool HasAnythingFor(Character player) => Items.Values.Any(itemEntry => IsFor(player, itemEntry));

    /// <summary>
    /// Takes the bag off the corpse for a player when only things for others are left in it
    /// </summary>
    private void HideWhenEmptyFor(Character player)
    {
        if (Items.Count > 0 && !HasAnythingFor(player))
            player.SendPacket(new SCLootableStatePacket(LootOwnerType, LootOwner.ObjId, false));
    }

    /// <summary>
    /// Tries to add a LootingContainerItemEntry's item to the player's Bag, does not actually remove the itemEntry
    /// </summary>
    /// <param name="player"></param>
    /// <param name="itemIndex"></param>
    /// <param name="itemEntry"></param>
    /// <param name="didLootAll"></param>
    /// <returns>Returns true if the item was granted to the player</returns>
    public bool TryTakeLoot(Character player, ushort itemIndex, LootingContainerItemEntry itemEntry, bool didLootAll)
    {
        lock (ItemsLock)
        {
            return TryTakeLootLocked(player, itemIndex, itemEntry, didLootAll);
        }
    }

    private bool TryTakeLootLocked(Character player, ushort itemIndex, LootingContainerItemEntry itemEntry, bool didLootAll)
    {
        var lootTarget = player;
        // If itemEntry not specified, grab it from its index
        itemEntry ??= Items.GetValueOrDefault(itemIndex);

        // Invalid item?
        if (itemEntry == null)
            return false;

        // Check if it's already claimed by somebody else
        if (itemEntry.HighestRoller > 0 && itemEntry.HighestRoller != player.Id)
        {
            if (itemEntry.HighestRoller > 0)
            {
                player.SendErrorMessage(ErrorMessageType.NoPermissionToLoot, itemEntry.HighestRoller);
            }
            player.SendPacket(new SCLootItemFailedPacket(ErrorMessageType.NoPermissionToLoot, LootOwnerType, LootOwner.ObjId, itemEntry.ItemIndex, itemEntry.Item.TemplateId));
            return false;
        }

        // Check for quest items eligibility
        if (itemEntry.Item.Template.LootQuestId > 0)
        {
            if (!player.Quests.HasQuest(itemEntry.Item.Template.LootQuestId))
            {
                player.SendPacket(new SCLootItemFailedPacket(ErrorMessageType.NeedQuestToInteract, LootOwnerType, LootOwner.ObjId, itemEntry.ItemIndex, itemEntry.Item.TemplateId));
                return false;
            }
        }

        // Most quest items are there for each member of the party
        if (itemEntry.Item.Template.LootMulti && EligiblePlayers.Contains(player) && itemEntry.Item.Template is not BackpackTemplate)
            return TryTakeOwnCopy(player, itemEntry, didLootAll);

        // Check if we already have looting right, if so, try to loot again
        if (itemEntry.HighestRoller == player.Id)
        {
            return TryDistributeLootToPlayer(player, itemEntry, didLootAll);
        }

        // Check if rolls in progress (for more than one player only)
        if (itemEntry.PlayerRolls.Count > 1)
        {
            return false;
        }

        // Do the Team looting rules require us to do a manual roll?
        var rollMandatory = (TeamLootingRule.MinimumGrade > 0 && itemEntry.Item.Grade >= TeamLootingRule.MinimumGrade) || (TeamLootingRule.RollForBindOnPickup && itemEntry.Item.Template.BindType == ItemBindType.BindOnPickup);

        // A quest item only goes to someone who has the quest
        var candidates = EligiblePlayers.Where(member => HasQuestFor(member, itemEntry.Item)).ToHashSet();

        // Check the other party/raid loot settings (if applicable)
        var allowLootingNow = false;
        switch (TeamLootingRule.LootMethod)
        {
            case LootingRuleMethod.FreeForAll:
                allowLootingNow = true;
                break;
            case LootingRuleMethod.RotateWinner:
                if (candidates.Count <= 1)
                {
                    // Only one possible player, so always allow 
                    allowLootingNow = true;
                }
                else if (KillerTeam != null)
                {
                    // Kill credits go to a team, pick a winner at random
                    while (candidates.Count > 0)
                    {
                        var winner = KillerTeam.GetNextLootWinner(candidates, itemEntry.Owner.LootOwner);
                        if (winner == null)
                            break;

                        itemEntry.HighestRoller = winner.Id;
                        if (TryDistributeLootToPlayer(winner, itemEntry, didLootAll))
                            return winner == player;

                        // The item waits for a player with a full bag, a bot never comes back for it
                        if (!BotManager.IsBot(winner))
                            return false;
                        itemEntry.HighestRoller = 0;
                        candidates.Remove(winner);
                    }

                    allowLootingNow = true;
                    rollMandatory = false;
                }
                else
                {
                    Logger.Warn($"TryTakeLoot, We have no valid Team to apply {TeamLootingRule.LootMethod} to. Reverting it to public as a failsafe");
                    allowLootingNow = true;
                    rollMandatory = false;
                    TeamLootingRule.LootMethod = LootingRuleMethod.Public;
                }

                // TODO: Handle edge-case where party is removed before rolls are executed
                break;
            case LootingRuleMethod.LootMaster:
                allowLootingNow = true;
                lootTarget = WorldManager.Instance.GetCharacterById(TeamLootingRule.LootMaster) ?? player;
                if (!HasQuestFor(lootTarget, itemEntry.Item))
                    lootTarget = player;
                // TODO: verify if looting range matters
                break;
            case LootingRuleMethod.Public:
                allowLootingNow = true;
                rollMandatory = false;
                break;
        }

        if (allowLootingNow == false)
        {
            return false;
        }

        // If a roll is required, then add all eligible players to the roll pool
        if (rollMandatory && itemEntry.HighestRoller <= 0 && !itemEntry.EveryonePassed)
        {
            foreach (var eligiblePlayer in candidates)
            {
                itemEntry.PlayerRolls.TryAdd(eligiblePlayer, 0);
            }
        }

        //  If more than one person needs to roll, send out rolls to all players
        if (itemEntry.PlayerRolls.Count > 1)
        {
            StartRolling(itemEntry);
            return itemEntry.HighestRoller == player.Id && !Items.ContainsKey(itemEntry.ItemIndex);
        }

        // TODO: Handle pickup limit, not sure if we should prevent looting/rolling in the first place, or just prevent adding to inventory

        return TryDistributeLootToPlayer(lootTarget, itemEntry, didLootAll);
    }

    /// <summary>
    /// Asks everybody for a roll, members with an automatic bid type get their answer right away
    /// </summary>
    private void StartRolling(LootingContainerItemEntry itemEntry)
    {
        var automatic = new List<(Character Player, bool Roll)>();
        foreach (var character in itemEntry.PlayerRolls.Keys)
        {
            switch (KillerTeam?.GetDiceBidRule(character.Id))
            {
                case DiceBidRuleKind.AutoAccept:
                    automatic.Add((character, true));
                    break;
                case DiceBidRuleKind.AutoGiveUp:
                    automatic.Add((character, false));
                    break;
                default:
                    character.SendPacket(new SCLootDicePacket(itemEntry.Item));
                    break;
            }
        }

        foreach (var (character, roll) in automatic)
            DoPlayerRollLocked(character, itemEntry.ItemIndex, roll);
    }

    /// <summary>
    /// Player manually closes the loot bag
    /// </summary>
    /// <param name="player"></param>
    /// <param name="itemIndex"></param>
    /// <param name="ownerType"></param>
    /// <param name="ownerObjId"></param>
    /// <param name="b"></param>
    public void CloseBag(Character player, ushort itemIndex, LootOwnerType ownerType, uint ownerObjId, byte b)
    {
        lock (ItemsLock)
        {
            OpenedBy.Remove(player);
        }
    }

    /// <summary>
    /// Apply a player roll to loot
    /// </summary>
    /// <param name="player"></param>
    /// <param name="itemIndex"></param>
    /// <param name="rollRequest"></param>
    public void DoPlayerRoll(Character player, ushort itemIndex, bool rollRequest)
    {
        lock (ItemsLock)
        {
            DoPlayerRollLocked(player, itemIndex, rollRequest);
        }
    }

    private void DoPlayerRollLocked(Character player, ushort itemIndex, bool rollRequest)
    {
        var itemEntry = Items.GetValueOrDefault(itemIndex);
        if (itemEntry == null)
            return;

        // Only those who were asked can answer, and only once
        if (!itemEntry.PlayerRolls.TryGetValue(player, out var earlierRoll) || earlierRoll != 0)
            return;

        var rollResult = !rollRequest
            ? (sbyte)-1
            : UseDiceRules ? LootDiceRules.Roll(Random.Shared.Next) : (sbyte)Random.Shared.Next(1, 100);
        itemEntry.PlayerRolls[player] = rollResult;

        // Notify the others of this roll result
        foreach (var targetPlayer in itemEntry.PlayerRolls.Keys)
        {
            targetPlayer.SendPacket(new SCLootDiceNotifyPacket(player.Name, itemEntry.Item, rollResult));
        }

        // Check if everybody has rolled
        if (itemEntry.PlayerRolls.Any(m => m.Value == 0))
            return;

        FinishRolling(itemEntry);
    }

    /// <summary>
    /// Handle the distribution when all rolls are finished
    /// </summary>
    /// <param name="itemEntry"></param>
    private void FinishRolling(LootingContainerItemEntry itemEntry)
    {
        // All done? Send summary as well to all
        foreach (var (targetPlayer, _) in itemEntry.PlayerRolls)
        {
            targetPlayer?.SendPacket(new SCLootDiceSummaryPacket(LootOwnerType, LootOwner.ObjId, itemEntry.ItemIndex, itemEntry.PlayerRolls));
        }

        Character winner;
        if (UseDiceRules)
        {
            var picked = LootDiceRules.PickWinner(itemEntry.PlayerRolls, Random.Shared.Next);
            if (picked == null)
            {
                // Everybody passed or didn't answer, set it to public.
                itemEntry.EveryonePassed = true;
                itemEntry.PlayerRolls.Clear();
                return;
            }
            winner = picked;
        }
        else
        {
            // Legacy selection kept for AAEMU_LOOT_DICE_RULES=0.
            var positiveRolls = itemEntry.PlayerRolls
                .Where(x => x.Value > 0)
                .Select(x => (int)x.Value)
                .ToList();
            var highestResult = positiveRolls.Count > 0 ? positiveRolls.Max() : 0;
            var highestEntries = itemEntry.PlayerRolls
                .Where(x => x.Value == highestResult)
                .OrderBy(x => x.Value)
                .ToList();

            if (highestEntries.Count <= 0)
            {
                itemEntry.PlayerRolls.Clear();
                return;
            }

            winner = highestEntries[Random.Shared.Next(highestEntries.Count)].Key;
        }

        // Mark winner
        itemEntry.HighestRoller = winner.Id;
        if (TryDistributeLootToPlayer(winner, itemEntry, false) || !BotManager.IsBot(winner))
            return;

        // A bot that can not take its prize leaves it to the others
        itemEntry.HighestRoller = 0;
        itemEntry.EveryonePassed = true;
        itemEntry.PlayerRolls.Clear();
    }

    /// <summary>
    /// Gives a player their own copy, the item stays for the other members who can use it
    /// </summary>
    private bool TryTakeOwnCopy(Character player, LootingContainerItemEntry itemEntry, bool didLootAll)
    {
        if (itemEntry.TakenBy.Contains(player.Id) || !TryGiveItem(player, itemEntry, didLootAll))
            return false;

        itemEntry.TakenBy.Add(player.Id);
        // Bots get theirs right away, so that the corpse does not wait for them
        foreach (var bot in EligiblePlayers.Where(member => BotManager.IsBot(member) && IsFor(member, itemEntry)).ToArray())
        {
            itemEntry.TakenBy.Add(bot.Id);
            TryGiveItem(bot, itemEntry, false);
        }

        if (EligiblePlayers.Any(member => IsFor(member, itemEntry)))
            HideWhenEmptyFor(player);
        else
            RemoveEntry(itemEntry);
        return true;
    }

    private bool TryDistributeLootToPlayer(Character player, LootingContainerItemEntry itemEntry, bool didLootAll)
    {
        if (!TryGiveItem(player, itemEntry, didLootAll))
            return false;

        RemoveEntry(itemEntry);
        return true;
    }

    private void RemoveEntry(LootingContainerItemEntry itemEntry)
    {
        Items.Remove(itemEntry.ItemIndex);
        if (Items.Count <= 0)
            UpdateLootState();
    }

    /// <summary>
    /// Puts the item into the bag of a player without taking it out of the loot
    /// </summary>
    private bool TryGiveItem(Character player, LootingContainerItemEntry itemEntry, bool didLootAll)
    {
        // Somebody else took it since the caller looked
        if (Items.GetValueOrDefault(itemEntry.ItemIndex) != itemEntry)
            return false;

        var freeSpace = player.Inventory.Bag.SpaceLeftForItem(itemEntry.Item, out _);
        if (freeSpace < itemEntry.Item.Count)
        {
            // player.SendErrorMessage(ErrorMessageType.BagFull);
            player.SendPacket(new SCLootItemFailedPacket(ErrorMessageType.BagFull, LootOwnerType, LootOwner.ObjId, itemEntry.ItemIndex, itemEntry.Item.TemplateId));
            return false;
        }

        var fullOldItemId = itemEntry.Item.Id;

        // var objId = (uint)(lootDropItem.Id >> 32);
        if (itemEntry.Item.TemplateId == (int)ItemConstants.Coins)
        {
            player.AddMoney(SlotType.Inventory, itemEntry.Item.Count);
        }
        else if (ItemManager.Instance.IsAutoEquipTradePack(itemEntry.Item.TemplateId))
        {
            // Auto-equip tradepack item branch.
            // Attempt to remove the current backpack item to free up the slot.
            if (player.Inventory.TakeoffBackpack(ItemTaskType.RecoverDoodadItem, true))
            {
                itemEntry.Item.Id = ItemIdManager.Instance.GetNextId();
                // Try to add the new item to the Equipment container's Backpack slot.
                if (!player.Inventory.Equipment.AddOrMoveExistingItem(ItemTaskType.RecoverDoodadItem, itemEntry.Item, (int)EquipmentItemSlot.Backpack))
                {
                    // If adding fails, release the item ID and restore original.
                    ItemIdManager.Instance.ReleaseId((uint)itemEntry.Item.Id);
                    itemEntry.Item.Id = fullOldItemId;
                    player.SendPacket(new SCLootItemFailedPacket(ErrorMessageType.BagFull, LootOwnerType, LootOwner.ObjId, itemEntry.ItemIndex, itemEntry.Item.TemplateId));
                    return false;
                }
                else
                {
                    Logger.Trace("AutoEquipTradePack: Tradepack item added to Equipment container successfully.");
                }
            }
            else
            {
                Logger.Warn("AutoEquipTradePack: Failed to take off backpack for auto-equip tradepack item TemplateId={0}.", itemEntry.Item.TemplateId);
                player.SendPacket(new SCLootItemFailedPacket(ErrorMessageType.BagFull, LootOwnerType, LootOwner.ObjId, itemEntry.ItemIndex, itemEntry.Item.TemplateId));
                return false;
            }
        }
        else
        {
            // AcquireDefaultItem creates the item and its id itself. Allocating an id here
            // (as the old code did) leaked it: nothing used or released it.
            if (!player.Inventory.Bag.AcquireDefaultItem(didLootAll ? ItemTaskType.LootAll : ItemTaskType.Loot, itemEntry.Item.TemplateId, itemEntry.Item.Count, itemEntry.Item.Grade))
            {
                // Send a bag full fail message
                // player.SendErrorMessage(ErrorMessageType.BagFull);
                player.SendPacket(new SCLootItemFailedPacket(ErrorMessageType.BagFull, LootOwnerType, LootOwner.ObjId, itemEntry.ItemIndex, itemEntry.Item.TemplateId));
                return false;
            }
        }
        // TODO: check what packet this sends to others
        player.SendPacket(new SCLootItemTookPacket(itemEntry.Item.TemplateId, itemEntry.ItemIndex, LootOwnerType, LootOwner.ObjId, itemEntry.Item.Count));
        return true;
    }

    /// <summary>
    /// Forces any ongoing loot rolls to end by making the remaining players auto-pass
    /// </summary>
    private void ForceLootRollToFinish()
    {
        foreach (var (_, itemEntry) in Items)
        {
            if (itemEntry.PlayerRolls.All(m => m.Value != 0))
                continue;

            foreach (var (player, roll) in itemEntry.PlayerRolls)
            {
                if (roll == 0)
                {
                    itemEntry.PlayerRolls[player] = -1;
                    // Notify the others of this roll result (not sure if we should add this)
                    // foreach (var targetPlayer in itemEntry.PlayerRolls.Keys)
                    // {
                    //     targetPlayer.SendPacket(new SCLootDiceNotifyPacket(player.Name, itemEntry.Item, -1));
                    // }
                }
            }

            FinishRolling(itemEntry);
        }
    }

    public void MakeLootPublic()
    {
        lock (ItemsLock)
        {
            ForceLootRollToFinish();
            if (Items.Count <= 0)
                return;
        }

        // Force full public looting for all non-claimed items
        TeamLootingRule.LootMethod = LootingRuleMethod.Public;
        TeamLootingRule.MinimumGrade = 0;
        TeamLootingRule.RollForBindOnPickup = false;

        // Broadcast the new state it to everybody nearby
        LootOwner?.BroadcastPacket(new SCLootableStatePacket(LootOwnerType, LootOwner.ObjId, true), false);
    }

    public bool CanMakePublic()
    {
        lock (ItemsLock)
        {
            return TeamLootingRule != null &&
                   TeamLootingRule.LootMethod != LootingRuleMethod.Public &&
                   Items.Count > 0 &&
                   CreationTime > DateTime.MinValue &&
                   CreationTime.AddSeconds(MakeLootPublicTime) <= DateTime.UtcNow;
        }
    }
}
