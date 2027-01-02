using System.Runtime.InteropServices;
using AAEmu.Commons.Utils;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Models.Game.Achievement.Enums;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.DoodadObj;
using AAEmu.Game.Models.Game.Items.Actions;
using AAEmu.Game.Models.Game.Items.Templates;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Units;
using NLog;

namespace AAEmu.Game.Models.Game.Items.Loots;

public class LootPack
{
    private static Logger Logger { get; } = LogManager.GetCurrentClassLogger();
    public uint Id { get; init; }
    public uint GroupCount { get; set; }
    public List<Loot> Loots { get; init; }
    public Dictionary<uint, LootGroups> Groups { get; init; }
    public Dictionary<uint, LootActabilityGroups> ActabilityGroups { get; init; }
    public Dictionary<uint, List<Loot>> LootsByGroupNo { get; init; }

    // unused private List<(uint itemId, int count, byte grade)> _generatedPack;

    /// <summary>
    /// Generates the contents of a LootPack, in the form of a list of tuples. This list is stored internally
    /// </summary>
    /// <param name="player">Player whose loot multipliers need to be used</param>
    /// <param name="actabilityType">Actability that triggered the Loot generation</param>
    /// <param name="inheritedGrade">Grade to inherit (Optional)</param>
    /// <returns></returns>
    public List<(uint itemId, int count, byte grade, uint originalGroup)> GeneratePack(Character player, ActabilityType actabilityType, byte? inheritedGrade = null)
    {
        var lootDropRate = (100f + player.DropRateMul) / 100f;
        var lootGoldRate = (100f + player.LootGoldMul) / 100f;
        return GeneratePackNewV2(lootDropRate, lootGoldRate, player, actabilityType, inheritedGrade);
    }

    /// <summary>
    /// Generates the contents of a LootPack, in the form of a list of tuples. This list is stored internally
    /// </summary>
    /// <param name="lootDropRate">1.0f = 100%</param>
    /// <param name="lootGoldRate">1.0f = 100% applies to coins item only</param>
    /// <param name="player">The player the loot is generated for, currently only used to handle exclusions</param>
    /// <returns></returns>
    private List<(uint itemId, int count, byte grade)> GeneratePack(float lootDropRate, float lootGoldRate, ICharacter player)
    {
        // Use 8000022 as an example

        var items = new List<(uint itemId, int count, byte grade)>();

        // Logger.Info($"Rolling loot pack {Id} containing max group Id: {GroupCount}");

        // For every group
        for (uint gIdx = 0; gIdx <= GroupCount; gIdx++)
        {
            var hasLootGroup = false;
            var lootGradeDistributionId = 0u;
            var alwaysDropGroup = gIdx == 0;

            if (!LootsByGroupNo.ContainsKey(gIdx))
                continue;

            // Logger.Debug($"Rolling loot with pack {Id}, Group {gIdx}/{GroupCount}, checking Groups conditions");

            // If that group has a LootGroup, roll the dice
            if (Groups.TryGetValue(gIdx, out var lootGroup))
            {
                hasLootGroup = true;
                lootGradeDistributionId = lootGroup.ItemGradeDistributionId;
                var dice = (long)Random.Shared.Next(0, 10000000);

                // Use generic loot multiplier for the groups ?
                dice = (long)Math.Floor(dice / (lootDropRate * AppConfiguration.Instance.World.LootRate));

                // Logger.Debug($"Rolling loot with pack {Id}, GroupNo {gIdx} rolled {dice}/{lootGroup.DropRate}");

                if (lootGroup.DropRate > 0 && dice > lootGroup.DropRate)
                    continue;
            }

            // Logger.Debug($"Rolling loot with pack {Id}, Group {gIdx}/{GroupCount}, checking ActAbilityGroups conditions");

            // If that group has a LootActGroup, roll the dice
            if (ActabilityGroups.TryGetValue(gIdx, out var actabilityGroup))
            {
                var dice = (long)Random.Shared.Next(0, 10000);

                // Use generic loot multiplier for the ActGroups ?
                dice = (long)Math.Floor(dice / (lootDropRate * AppConfiguration.Instance.World.LootRate));

                // Logger.Debug($"Rolling loot with pack {Id}, ActAbilityGroupNo {gIdx} rolled {dice}/{actabilityGroup.MinDice}~{actabilityGroup.MaxDice}");

                // TODO: Use MinDice for something as well?
                if (dice > actabilityGroup.MaxDice)
                    continue;
            }

            var loots = LootsByGroupNo[gIdx];
            if (loots == null || loots.Count == 0)
                continue;

            var uniqueItemDrop = loots[0].DropRate == 1;
            var itemRoll = Random.Shared.Next(0, 10000000);

            // Apply multiplier for loot drop rate
            itemRoll = (int)Math.Round(itemRoll / lootDropRate);

            var itemStackingRoll = 0u;

            List<Loot> selected = [];

            if (alwaysDropGroup == false && (uniqueItemDrop || hasLootGroup || GroupCount <= 1))
            {
                selected.Add(loots.RandomElementByWeight(l => l.DropRate));
            }
            else
            {
                selected.AddRange(loots.Where(loot => loot.AlwaysDrop || loot.DropRate == 10000000 || alwaysDropGroup).ToList());

                foreach (var loot in loots.Where(loot => !(loot.AlwaysDrop || loot.DropRate == 10000000 || alwaysDropGroup)))
                {
                    if (alwaysDropGroup)
                    {
                        selected.Add(loot);
                        continue;
                    }
                    if (loot.DropRate + itemStackingRoll < itemRoll)
                    {
                        itemStackingRoll += loot.DropRate;
                        continue;
                    }

                    // itemStackingRoll += loot.DropRate;

                    selected.Add(loot);
                    break;
                }
            }

            foreach (var selectedPack in selected)
            {
                // If it's a quest item, check if target player has the quest active, else skip it.
                if (player != null)
                {
                    var itemTemplate = ItemManager.Instance.GetTemplate(selectedPack.ItemId);
                    if (itemTemplate?.LootQuestId > 0 && !player.Quests.HasQuest(itemTemplate.LootQuestId))
                        continue;
                }
                
                var lootCount = Random.Shared.Next(selectedPack.MinAmount, selectedPack.MaxAmount + 1);

                var grade = selectedPack.GradeId;
                if (lootGradeDistributionId > 0)
                    grade = GetGradeFromDistribution(lootGradeDistributionId);

                // Multiply gold as needed
                if (selectedPack.ItemId == (uint)ItemConstants.Coins)
                    lootCount = (int)Math.Round(lootCount * (lootGoldRate * AppConfiguration.Instance.World.GoldLootMultiplier));

                items.Add((selectedPack.ItemId, lootCount, grade));
            }
        }

        // unused _generatedPack = items;
        return items;
    }

    /// <summary>
    /// Generates the contents of a LootPack, in the form of a list of tuples. This list is stored internally
    /// New experimental version V2
    /// </summary>
    /// <param name="lootDropRate">1.0f = 100%</param>
    /// <param name="lootGoldRate">1.0f = 100% applies to coins item only</param>
    /// <param name="player">The player the loot is generated for, currently only used to handle exclusions</param>
    /// <param name="actabilityType">AbilityType used to initiate the loot generation (used to calculate bonus)</param>
    /// <param name="inheritedGrade">Grade to inherit (Optional)</param>
    /// <returns></returns>
    public List<(uint itemId, int count, byte grade, uint lootGroupOrigin)> GeneratePackNewV2(float lootDropRate, float lootGoldRate, Character player, ActabilityType actabilityType, byte? inheritedGrade = null,
        IReadOnlyCollection<Character> looters = null)
    {
        // In a party anyone's quest counts, not only the quests of whoever dealt the last blow
        var checksQuests = player != null || looters is { Count: > 0 };
        bool HasQuest(uint questId) => looters is { Count: > 0 } ? looters.Any(looter => looter.Quests?.HasQuest(questId) == true) : player.Quests.HasQuest(questId);

        var items = new List<(uint itemId, int count, byte grade, uint lootGroupOrigin)>();

        foreach (var (groupNo, groupLootList) in LootsByGroupNo)
        {
            var group = Groups.Values.FirstOrDefault(g => g.GroupNo == groupNo);
            // If group is defined, use it's DropRate for group rolls
            var groupRate = group is { DropRate: > 0 } ? group.DropRate / 10_000_000f : 1f;

            var selectedItemsByGroup = new Dictionary<uint, List<Loot>>();
            // Filter items
            if (groupNo <= 0)
            {
                foreach (var loot in groupLootList)
                {
                    // Check for Quest loot drops
                    var itemTemplate = ItemManager.Instance.GetTemplate(loot.ItemId);
                    if (itemTemplate?.LootQuestId > 0 && checksQuests)
                    {
                        // Skip item if player does not have quest
                        if (!HasQuest(itemTemplate.LootQuestId))
                            continue;
                    }

                    // Roll each item
                    var requiresDice = (long)Math.Floor(loot.DropRate * lootDropRate * AppConfiguration.Instance.World.LootRate);
                    var dice = (long)Random.Shared.Next(0, 10_000_000);
                    if (dice < requiresDice || loot.AlwaysDrop)
                    {
                        if (!selectedItemsByGroup.ContainsKey(loot.Group))
                            selectedItemsByGroup.Add(loot.Group, []);
                        selectedItemsByGroup[loot.Group].Add(loot);
                    }
                }
            }
            else
            {
                // Roll group
                var requiresDice = (long)Math.Floor(10_000_000f * groupRate * lootDropRate * AppConfiguration.Instance.World.LootRate);
                var dice = (long)Random.Shared.Next(0, 10_000_000);
                if (dice < requiresDice)
                {
                    var tmpSelectedItemsByGroup = new Dictionary<uint, List<Loot>>();
                    var tmpSelectedQuestItemsByGroup = new Dictionary<uint, List<Loot>>();
                    // Sort mixed quest / non-quest items
                    foreach (var loot in groupLootList)
                    {
                        var itemTemplate = ItemManager.Instance.GetTemplate(loot.ItemId);
                        // An item this client does not have must not take the place of one that it has
                        if (itemTemplate == null)
                            continue;

                        // Check for questS itemS in group
                        if (itemTemplate.LootQuestId > 0 && checksQuests)
                        {
                            // Add item if player has quest
                            if (HasQuest(itemTemplate.LootQuestId))
                            {
                                // TODO Add Loot rate for quest items ???
                                if (!tmpSelectedQuestItemsByGroup.ContainsKey(groupNo))
                                    tmpSelectedQuestItemsByGroup.Add(groupNo, []);
                                tmpSelectedQuestItemsByGroup[groupNo].Add(loot);
                            }
                        }
                        // Non quest items
                        else
                        {
                            // Check if this loot uses ActAbilityGroup dice
                            var actGroup = ActabilityGroups.Values.FirstOrDefault(g => g.GroupId == loot.Group);
                            if (actGroup != null)
                            {
                                var actDice = (long)Random.Shared.Next(0, 10_000);
                                // Use generic loot multiplier for the ActGroups ?
                                actDice = (long)Math.Floor(actDice / (lootDropRate * AppConfiguration.Instance.World.LootRate));

                                var actLevelMultiplier = 1f;
                                if (player != null && player.Actability.Actabilities.TryGetValue((byte)actabilityType, out var actAbility))
                                {
                                    actLevelMultiplier *= actAbility.GetLootMultiplier();
                                }

                                // TODO: Use MinDice for something as well?
                                // TODO: Make ActAbility skill level of the player matter
                                if (actDice * actLevelMultiplier > actGroup.MaxDice)
                                {
                                    continue;
                                }
                            }
                            if (!tmpSelectedItemsByGroup.ContainsKey(groupNo))
                                tmpSelectedItemsByGroup.Add(groupNo, []);
                            tmpSelectedItemsByGroup[groupNo].Add(loot);
                        }
                    }
                    // The group was rolled above, now one of its items is picked
                    if (tmpSelectedItemsByGroup.Count > 0)
                    {
                        var loot = PickByRate(tmpSelectedItemsByGroup[groupNo], Random.Shared.NextDouble());
                        selectedItemsByGroup.Add(loot.Group, [loot]);
                    }
                    // Merge quests items in selected items
                    if (tmpSelectedQuestItemsByGroup.Count > 0)
                        foreach (var loot in tmpSelectedQuestItemsByGroup[groupNo])
                        {
                            // A group can consist of quest items only
                            if (!selectedItemsByGroup.TryGetValue(loot.Group, out var selected))
                                selectedItemsByGroup.Add(loot.Group, selected = []);
                            // Skip quest item if it was randomly selected
                            if (selected.Contains(loot))
                                continue;
                            selected.Add(loot);
                        }
                }
            }
            // No matches found
            if (selectedItemsByGroup.Count <= 0)
                continue;
            // Finalize items loot list
            foreach (var (groupId, loots) in selectedItemsByGroup)
            {
                foreach (var loot in loots)
                {
                    // Roll amount
                    var countToAddNow = Random.Shared.Next(loot.MinAmount, loot.MaxAmount + 1);
                    // Item Coin
                    if (loot.ItemId == (uint)ItemConstants.Coins)
                        countToAddNow = (int)Math.Round(countToAddNow * lootGoldRate * AppConfiguration.Instance.World.GoldLootMultiplier);
                    // Choose grade
                    var generatedGrade = inheritedGrade ?? loot.GradeId;
                    if (inheritedGrade == null && group?.ItemGradeDistributionId > 0)
                        generatedGrade = GetGradeFromDistribution(group.ItemGradeDistributionId);
                    // Add selected item to final item
                    items.Add((loot.ItemId, countToAddNow, generatedGrade, loot.Group));
                }
            }
        }
        return items;
    }

    /// <summary>
    /// Picks one item of a group. The drop rates are shares, in many groups every item has the rate 1.
    /// </summary>
    /// <param name="loots">The items of the group, at least one</param>
    /// <param name="roll">A number from 0 up to but not including 1</param>
    internal static Loot PickByRate(IReadOnlyList<Loot> loots, double roll)
    {
        var total = loots.Sum(loot => (double)loot.DropRate);
        if (total <= 0)
            return loots[(int)(roll * loots.Count)];

        var rest = roll * total;
        foreach (var loot in loots)
        {
            if (rest < loot.DropRate)
                return loot;
            rest -= loot.DropRate;
        }

        return loots[^1];
    }

    /// <summary>
    /// Generates the contents of a LootPack, in the form of a list of tuples. This list is stored internally
    /// New experimental version
    /// </summary>
    /// <param name="lootDropRate">1.0f = 100%</param>
    /// <param name="lootGoldRate">1.0f = 100% applies to coins item only</param>
    /// <param name="player">The player the loot is generated for, currently only used to handle exclusions</param>
    /// <param name="actabilityType">AbilityType used to initiate the loot generation (used to calculate bonus)</param>
    /// <param name="doNotPreFilter"></param>
    /// <returns></returns>
    public List<(uint itemId, int count, byte grade, uint lootGroupOrigin)> GeneratePackNew(float lootDropRate, float lootGoldRate, Character player, ActabilityType actabilityType, bool doNotPreFilter)
    {
        var items = new List<(uint itemId, int count, byte grade, uint lootGroupOrigin)>();

        foreach (var (groupNo, groupLootList) in LootsByGroupNo)
        {
            var group = Groups.Values.FirstOrDefault(g => g.GroupNo == groupNo);
            // If group is defined, use it's DropRate for calculations 
            var groupRate = group is { DropRate: > 0 } ? group.DropRate / 100_000f : 1f;

            var selectedItemsByGroup = new Dictionary<uint, List<Loot>>();

            foreach (var loot in groupLootList)
            {
                // Check if this loot uses ActAbilityGroup dice
                var actGroup = ActabilityGroups.Values.FirstOrDefault(g => g.GroupId == loot.Group);
                if (actGroup != null)
                {
                    var actDice = (long)Random.Shared.Next(0, 10_000);
                    // Use generic loot multiplier for the ActGroups ?
                    actDice = (long)Math.Floor(actDice / (lootDropRate * AppConfiguration.Instance.World.LootRate));

                    var actLevelMultiplier = 1f;
                    if (player != null && player.Actability.Actabilities.TryGetValue((byte)actabilityType, out var actAbility))
                    {
                        actLevelMultiplier *= actAbility.GetLootMultiplier();
                    }

                    // TODO: Use MinDice for something as well?
                    // TODO: Make ActAbility skill level of the player matter
                    if (actDice * actLevelMultiplier > actGroup.MaxDice)
                    {
                        continue;
                    }
                }

                // Check for Quest loot drops
                var itemTemplate = ItemManager.Instance.GetTemplate(loot.ItemId);
                if (itemTemplate?.LootQuestId > 0 && player != null)
                {
                    if (!player.Quests.HasQuest(itemTemplate.LootQuestId))
                        continue;
                }

                // Group 0 items will always need to be included
                if (loot.Group <= 0 || loot.AlwaysDrop || loot.DropRate == 10000000)
                {
                    ref var lootList = ref CollectionsMarshal.GetValueRefOrAddDefault(selectedItemsByGroup, 0u, out var exists); // replaced loot.Group==0 with 0 to make it easier to see.
                    if (!exists)
                        lootList = [];
                    lootList.Add(loot);
                    continue;
                }

                var itemRate = loot.DropRate > 1 ? loot.DropRate / 10_000_000f : 1f;
                var requiresDice = (long)Math.Floor(10_000_000f * groupRate * itemRate * lootDropRate);
                var dice = (long)Random.Shared.Next(0, 10000000);
                if (dice < requiresDice)
                {
                    if (!selectedItemsByGroup.ContainsKey(loot.Group))
                        selectedItemsByGroup.Add(loot.Group, []);
                    selectedItemsByGroup[loot.Group].Add(loot);
                }
            }

            // No matches found
            if (selectedItemsByGroup.Count <= 0)
                continue;

            foreach (var (groupId, loots) in selectedItemsByGroup)
            {
                if (loots.Count <= 0)
                    continue;

                // Always include all selected items if it's group 0
                if (groupId < 1)
                {
                    foreach (var loot in loots)
                    {
                        // Roll amount
                        var countToAddNow = Random.Shared.Next(loot.MinAmount, loot.MaxAmount + 1);
                        // Check for gold multiplier
                        if (loot.ItemId == (uint)ItemConstants.Coins)
                            countToAddNow = (int)Math.Round(countToAddNow * lootGoldRate);
                        var generatedGrade = loot.GradeId;
                        if (group?.ItemGradeDistributionId > 0)
                        {
                            generatedGrade = GetGradeFromDistribution(group.ItemGradeDistributionId);
                        }
                        items.Add((loot.ItemId, countToAddNow, generatedGrade, loot.Group));
                    }
                    continue;
                }

                if (doNotPreFilter == false)
                {
                    // If it's from a group higher than 1, pick one at random
                    var rngItem = Random.Shared.Next(loots.Count);
                    // Roll amount
                    var countToAdd = Random.Shared.Next(loots[rngItem].MinAmount, loots[rngItem].MaxAmount + 1);
                    // Check for gold multiplier
                    if (loots[rngItem].ItemId == (uint)ItemConstants.Coins)
                        countToAdd = (int)Math.Round(countToAdd * lootGoldRate);
                    var generatedGrade = loots[rngItem].GradeId;
                    if (group?.ItemGradeDistributionId > 0)
                    {
                        generatedGrade = GetGradeFromDistribution(group.ItemGradeDistributionId);
                    }

                    items.Add((loots[rngItem].ItemId, countToAdd, generatedGrade, loots[rngItem].Group));
                }
                else
                {
                    // If not pre-filtering, then add all items of within the group instead of a random one
                    // The caller of this function will need to manually pick a result they want to use
                    foreach (var loot in loots)
                    {
                        // Roll amount
                        var countToAddNow = Random.Shared.Next(loot.MinAmount, loot.MaxAmount + 1);
                        // Check for gold multiplier
                        if (loot.ItemId == (uint)ItemConstants.Coins)
                            countToAddNow = (int)Math.Round(countToAddNow * lootGoldRate);
                        var generatedGrade = loot.GradeId;
                        if (group?.ItemGradeDistributionId > 0)
                        {
                            generatedGrade = GetGradeFromDistribution(group.ItemGradeDistributionId);
                        }
                        items.Add((loot.ItemId, countToAddNow, generatedGrade, loot.Group));
                    }
                }
            }
        }

        return items;
    }

    /// <summary>
    /// Helper function to help find the owning player of a killing unit, either the player itself or the owners of the unit
    /// </summary>
    /// <param name="killer">Unit doing the killing blow</param>
    /// <returns></returns>
#pragma warning disable CA1859
    private ICharacter GetPlayerUsingKiller(IBaseUnit killer)
#pragma warning restore CA1859
    {
        if (killer is Character character)
            return character;

        if (killer is Units.Mate { OwnerObjId: > 0 } mate)
        {
            var mateOwner = mate.ParentWorld.GetBaseUnit(mate.OwnerObjId);
            if (mateOwner is Character mateOwnerCharacter)
                return mateOwnerCharacter;
        }
        else
        if (killer is Slave { OwnerType: BaseUnitType.Character } slave)
        {
            var slaveOwner = slave.ParentWorld.GetBaseUnit(slave.OwnerObjId);
            if (slaveOwner is Character slaveOwnerCharacter)
                return slaveOwnerCharacter;
        }
        else
        if (killer is Doodad { OwnerType: DoodadOwnerType.Character } doodad)
        {
            var doodadOwner = doodad.ParentWorld.GetBaseUnit(doodad.OwnerObjId);
            if (doodadOwner is Character slaveOwnerCharacter)
                return slaveOwnerCharacter;
        }

        return null;
    }

    /// <summary>
    /// Gives a lootpack to the specified player. It is possible to pass in a pre-generated list if we wanted to do some extra checks on our player's inventory.
    /// </summary>
    /// <param name="character"></param>
    /// <param name="actabilityType"></param>
    /// <param name="taskType"></param>
    /// <param name="generatedList"></param>
    /// <param name="inheritedGrade">Grade to inherit (Optional)</param>
    public bool GiveLootPack(Character character, ActabilityType actabilityType, ItemTaskType taskType, List<(uint itemId, int count, byte grade, uint originalGroup)> generatedList = null, byte? inheritedGrade = null)
    {
        // If it is not generated yet, generate loot pack info now
        generatedList ??= GeneratePack(character, actabilityType, inheritedGrade);

        // Not enough room to give the items, give none
        if (!CanGive(character, generatedList))
            return false;
        var given = false;
        var refused = false;
        var coinCount = 0;
        // Distribute the items (and coins)
        foreach (var (itemTemplateId, count, grade, _) in generatedList)
        {
            if (itemTemplateId == (uint)ItemConstants.Coins)
            {
                coinCount += count;
                //Coins can drop from multiple groups on the same item, collating.
                continue;
            }

            var gradeToAdd = GradeToAdd(ItemManager.Instance.GetTemplate(itemTemplateId), grade);

            if (!character.Inventory.TryAddNewItem(taskType, itemTemplateId, count, gradeToAdd))
            {
                // The items before this one are in the bag already, so the others are handed out as well
                Logger.Warn($"Unable to give loot to {character.Name} - ItemId: {itemTemplateId} x {count} at grade {gradeToAdd} (loot grade {grade})");
                refused = true;
                continue;
            }

            AchievementManager.Instance.ReportEvent(character, CharRecordKind.GetLootitem, itemTemplateId, count);
            given = true;
        }

        if (coinCount > 0)
        {
            //We have coins to give out.
            // Logger.Debug("{Category} - {Character} got {Amount} from lootpack {Lootpack}");
            character.AddMoney(SlotType.Inventory, coinCount, taskType);
            given = true;
        }

        return given || !refused;
    }

    private static int GradeToAdd(ItemTemplate template, byte grade) => template?.FixedGrade > 0 ? template.FixedGrade : grade > 1 ? grade : -1;

    /// <summary>
    /// Whether the bag has room for all of these items together and the character may own at least one of them
    /// </summary>
    /// <param name="character"></param>
    /// <param name="generatedList"></param>
    /// <param name="slotsFreed">Bag slots that become free before the items are given</param>
    internal static bool CanGive(Character character, List<(uint itemId, int count, byte grade, uint originalGroup)> generatedList, int slotsFreed = 0)
    {
        var bag = character.Inventory.Bag;
        var slots = 0;
        foreach (var items in generatedList.Where(item => item.itemId != (uint)ItemConstants.Coins)
                     .GroupBy(item => (item.itemId, Grade: GradeToAdd(ItemManager.Instance.GetTemplate(item.itemId), item.grade))))
        {
            var template = ItemManager.Instance.GetTemplate(items.Key.itemId);
            if (template == null)
                return false;

            var stackSize = Math.Max(1, template.MaxCount);
            bag.GetAllItemsByTemplate(template.Id, items.Key.Grade, out var stacks, out var owned);
            var left = items.Sum(item => item.count) - (stacks.Count * stackSize - owned);
            if (left > 0)
                slots += (left + stackSize - 1) / stackSize;
        }

        if (slots > bag.FreeSlotCount + slotsFreed)
            return false;

        return generatedList.Count == 0 || generatedList.Exists(item => item.itemId == (uint)ItemConstants.Coins ||
            bag.CheckPickupLimit(ItemManager.Instance.GetTemplate(item.itemId), item.count));
    }

    /// <summary>
    /// Counts the free bag slots that the guaranteed items of this pack take up
    /// </summary>
    internal int CountSlotsNeeded(Character character)
    {
        var slots = 0;
        foreach (var items in Loots.Where(loot => loot.Group == 0 && loot.AlwaysDrop && loot.ItemId != (uint)ItemConstants.Coins).GroupBy(loot => loot.ItemId))
        {
            var template = ItemManager.Instance.GetTemplate(items.Key);
            if (template == null || template.LootQuestId > 0 && !character.Quests.HasQuest(template.LootQuestId))
                continue;

            var stackSize = Math.Max(1, template.MaxCount);
            character.Inventory.Bag.GetAllItemsByTemplate(items.Key, -1, out var stacks, out var owned);
            var left = items.Sum(loot => loot.MaxAmount) - (stacks.Count * stackSize - owned);
            if (left > 0)
                slots += (left + stackSize - 1) / stackSize;
        }

        return slots;
    }

    private static byte GetGradeFromDistribution(uint id)
    {
        byte gradeId = 0;
        var distributions = ItemManager.Instance.GetGradeDistributions((byte)id);

        var array = new[]
        {
            distributions.Weight0, distributions.Weight1, distributions.Weight2, distributions.Weight3,
            distributions.Weight4, distributions.Weight5, distributions.Weight6, distributions.Weight7,
            distributions.Weight8, distributions.Weight9, distributions.Weight10, distributions.Weight11
        };

        var old = 0;
        var gradeDrop = Random.Shared.Next(0, 100);
        for (byte i = 0; i <= 11; i++)
        {
            if (gradeDrop <= array[i] + old)
            {
                gradeId = i;
                i = 11;
            }
            else
            {
                old += array[i];
            }
        }

        return gradeId;
    }
}
