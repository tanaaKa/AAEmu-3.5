using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game;

namespace AAEmu.UnitTests.Game.Models;

public class FamilyRulesTests
{
    [Test]
    public async Task HasRoom_UpToSevenMembers_IsTrue()
    {
        await Assert.That(FamilyRules.HasRoom(0)).IsTrue();
        await Assert.That(FamilyRules.HasRoom(Family.MaxMembers - 1)).IsTrue();
    }

    [Test]
    public async Task HasRoom_EightMembers_IsFalse()
    {
        var maxMembers = Family.MaxMembers;
        await Assert.That(maxMembers).IsEqualTo(8);
        await Assert.That(FamilyRules.HasRoom(Family.MaxMembers)).IsFalse();
        await Assert.That(FamilyRules.HasRoom(Family.MaxMembers + 1)).IsFalse();
    }

    [Test]
    [Arguments(0, 8)]
    [Arguments(1, 9)]
    [Arguments(2, 10)]
    [Arguments(5, 10)]
    public async Task GetMemberLimit_GrowsWithEveryTicket(int extraMembers, int expected)
    {
        FamilyMemberLimit[] limits = [new(9, 42262, 1), new(10, 42262, 2)];

        await Assert.That(FamilyRules.GetMemberLimit(limits, extraMembers)).IsEqualTo(expected);
        await Assert.That(FamilyRules.GetMemberLimit([], extraMembers)).IsEqualTo(8);
    }

    [Test]
    [Arguments("Oak", true)]
    [Arguments("House of Oak 2", true)]
    [Arguments("Müller", true)]
    [Arguments("Oa", false)]
    [Arguments("Twenty two letters abc", false)]
    [Arguments("Oak  Tree", false)]
    [Arguments(" Oak", false)]
    [Arguments("|cffOak", false)]
    [Arguments("Oak\n", false)]
    [Arguments(null, false)]
    public async Task IsName_AllowsLettersNumbersAndSingleSpaces(string name, bool expected)
    {
        await Assert.That(FamilyRules.IsName(name)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(1000u, 10L, 900u)]
    [Arguments(5u, 10L, 5u)]
    [Arguments(4000000000u, 10L, 3600000000u)]
    [Arguments(1000u, 250L, 0u)]
    public async Task GetExpAfterLeave_TakesAPart(uint exp, long percent, uint expected)
    {
        await Assert.That(FamilyRules.GetExpAfterLeave(exp, percent)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(2, 0, 100, true)]
    [Arguments(3, 0, 100, false)]
    [Arguments(9, 0, 100, false)]
    [Arguments(1, 0, 100, false)]
    [Arguments(2, 0, 3, false)]
    [Arguments(0, 3, 100, true)]
    [Arguments(0, 1, 100, false)]
    public async Task CanGetRole_NeedsAFreePlaceAndAWeek(int role, int current, int daysSinceChange, bool expected)
    {
        var now = DateTime.UtcNow;
        var family = new Family { Id = 1 };
        var member = new FamilyMember { Id = 1, Role = (byte)current, RoleChangedAt = now.AddDays(-daysSinceChange) };
        family.AddMember(member);
        family.AddMember(new FamilyMember { Id = 2, Role = 3 });
        var roles = new Dictionary<byte, int> { [1] = 1, [2] = 1, [3] = 1 };

        await Assert.That(FamilyRules.CanGetRole(family, member, (byte)role, roles, now, 7)).IsEqualTo(expected);
    }
}
