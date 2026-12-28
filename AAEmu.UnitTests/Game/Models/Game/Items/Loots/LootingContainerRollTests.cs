using System.Reflection;

using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Containers;
using AAEmu.Game.Models.Game.Items.Loots;
using AAEmu.Game.Models.Game.Items.Templates;
using AAEmu.Game.Models.Game.Team;
using AAEmu.Game.Models.Game.Units;

namespace AAEmu.UnitTests.Game.Models.Game.Items.Loots;

public class LootingContainerRollTests
{
    [Test]
    public async Task TryTakeLoot_AutoBid_AnswersOnlyForThatMember()
    {
        var (container, entry, members) = CreateLoot(DiceBidRuleKind.AutoAccept, DiceBidRuleKind.Default);

        var taken = container.TryTakeLoot(members[0], entry.ItemIndex, null, false);

        await Assert.That(taken).IsFalse();
        await Assert.That((int)entry.PlayerRolls[members[0]]).IsGreaterThan(0);
        await Assert.That((int)entry.PlayerRolls[members[1]]).IsEqualTo(0);
    }

    [Test]
    public async Task DoPlayerRoll_SecondAnswer_IsIgnored()
    {
        var (container, entry, members) = CreateLoot(DiceBidRuleKind.AutoGiveUp, DiceBidRuleKind.Default);
        container.TryTakeLoot(members[0], entry.ItemIndex, null, false);

        container.DoPlayerRoll(members[0], entry.ItemIndex, true);

        await Assert.That((int)entry.PlayerRolls[members[0]]).IsEqualTo(-1);
    }

    [Test]
    public async Task DoPlayerRoll_NotAsked_IsIgnored()
    {
        var (container, entry, _) = CreateLoot(DiceBidRuleKind.Default, DiceBidRuleKind.Default);
        var stranger = new Character(new UnitCustomModelParams()) { Id = 9, Name = "Stranger" };

        container.DoPlayerRoll(stranger, entry.ItemIndex, true);

        await Assert.That(entry.PlayerRolls.Count).IsEqualTo(0);
        await Assert.That(entry.HighestRoller).IsEqualTo(0u);
    }

    [Test]
    public async Task TryTakeLoot_EverybodyPasses_ItemNeedsNoOtherRoll()
    {
        var (container, entry, members) = CreateLoot(DiceBidRuleKind.AutoGiveUp, DiceBidRuleKind.AutoGiveUp);

        container.TryTakeLoot(members[0], entry.ItemIndex, null, false);

        await Assert.That(entry.EveryonePassed).IsTrue();
        await Assert.That(entry.PlayerRolls.Count).IsEqualTo(0);
        await Assert.That(entry.HighestRoller).IsEqualTo(0u);
    }

    private static (LootingContainer, LootingContainerItemEntry, Character[]) CreateLoot(params DiceBidRuleKind[] rules)
    {
        var team = new Team();
        var owner = new Unit { ObjId = 100 };
        var container = owner.LootingContainer;
        var members = rules.Select((_, i) => new Character(new UnitCustomModelParams()) { Id = (uint)(i + 1), Name = $"Member{i + 1}" }).ToArray();
        for (var i = 0; i < members.Length; i++)
        {
            team.AddMember(members[i]).member.DiceBidRule = rules[i];
            Property<HashSet<Character>>(container, "EligiblePlayers").Add(members[i]);
        }

        SetProperty(container, "KillerTeam", team);
        SetProperty(container, "TeamLootingRule", new LootingRule { LootMethod = LootingRuleMethod.FreeForAll, MinimumGrade = 2 });
        var item = new Item { TemplateId = 1, Template = new ItemTemplate { Id = 1 }, Grade = 4, Count = 1 };
        var entry = new LootingContainerItemEntry { Owner = container, ItemIndex = 1, Item = item };
        container.Items.Add(entry.ItemIndex, entry);
        return (container, entry, members);
    }

    private static T Property<T>(LootingContainer container, string name) =>
        (T)typeof(LootingContainer).GetProperty(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(container)!;

    private static void SetProperty(LootingContainer container, string name, object value) =>
        typeof(LootingContainer).GetProperty(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(container, value);
}
