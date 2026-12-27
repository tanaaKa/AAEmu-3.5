using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game.AI.v2.Params;
using AAEmu.Game.Models.Game.Units;
using AAEmu.Game.Models.Game.Units.Static;
using Microsoft.Data.Sqlite;

namespace AAEmu.UnitTests.Game.GameData;

public class AiEventRequirementsTests
{
    private const uint Stealth = 100;

    [Test]
    [Arguments(1, true)] // Has no requirements
    [Arguments(2, false)] // Asks for a buff that the unit does not have
    [Arguments(3, true)] // Asks for level 10
    [Arguments(4, false)] // Asks for level 50
    public async Task CanTriggerAiEvent_LooksAtTheUnitThatIsSeen(int aiEvent, bool expected)
    {
        var requirements = LoadRequirements();

        var result = requirements.CanTriggerAiEvent(new AiEvent { Id = aiEvent }, new Unit { Level = 20 });

        await Assert.That(result).IsEqualTo(expected);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task CanTriggerAiEvent_ForSomebodyHidden_NeedsTheBuff(bool isHidden)
    {
        var requirements = LoadRequirements();
        var buffs = Mock.Of<IBuffs>();
        buffs.CheckBuffTag(Stealth).Returns(isHidden);

        var result = requirements.CanTriggerAiEvent(new AiEvent { Id = 5 }, new Unit { Level = 20, Buffs = buffs.Object });

        await Assert.That(result).IsEqualTo(isHidden);
    }

    [Test]
    [Arguments(false, false)]
    [Arguments(true, true)]
    public async Task CanTriggerAiEvent_OneOfSeveralRequirements_IsEnoughOnlyWhenTheEventSaysSo(bool oneIsEnough, bool expected)
    {
        var requirements = LoadRequirements();

        var result = requirements.CanTriggerAiEvent(new AiEvent { Id = 6, OrUnitReqs = oneIsEnough }, new Unit { Level = 20 });

        await Assert.That(result).IsEqualTo(expected);
    }

    private static UnitRequirementsGameData LoadRequirements()
    {
        using var db = new SqliteConnection("Data Source=:memory:");
        db.Open();
        using var command = db.CreateCommand();
        command.CommandText = $"""
            CREATE TABLE unit_reqs (owner_id, owner_type, kind_id, value1, value2, value3, display_msg);
            INSERT INTO unit_reqs VALUES
            (1, 'Skill', {(uint)UnitReqsKindType.Level}, 50, 0, 0, 1),
            (2, 'AiEvent', {(uint)UnitReqsKindType.Buff}, 14712, 0, 0, 1),
            (3, 'AiEvent', {(uint)UnitReqsKindType.Level}, 10, 0, 0, 1),
            (4, 'AiEvent', {(uint)UnitReqsKindType.Level}, 50, 0, 0, 1),
            (5, 'AiEvent', {(uint)UnitReqsKindType.Level}, 10, 0, 0, 1),
            (5, 'AiEvent', {(uint)UnitReqsKindType.BuffTag}, {Stealth}, 0, 0, 1),
            (6, 'AiEvent', {(uint)UnitReqsKindType.Level}, 10, 0, 0, 1),
            (6, 'AiEvent', {(uint)UnitReqsKindType.Level}, 50, 0, 0, 1);
            """;
        command.ExecuteNonQuery();

        var requirements = new UnitRequirementsGameData();
        requirements.Load(db, db);
        return requirements;
    }
}
