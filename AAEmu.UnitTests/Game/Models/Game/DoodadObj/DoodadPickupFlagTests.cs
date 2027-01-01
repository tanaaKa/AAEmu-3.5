using AAEmu.Game.Models.Game.DoodadObj;

namespace AAEmu.UnitTests.Game.Models.Game.DoodadObj;

public class DoodadPickupFlagTests
{
    [Test]
    [Arguments("DoodadFuncLootItem", 0u, true)]
    [Arguments("DoodadFuncLootPack", 0u, true)]
    [Arguments("DoodadFuncLootItem", 13166u, false)]
    [Arguments("DoodadFuncRecoverItem", 0u, false)]
    [Arguments("DoodadFuncFakeUse", 0u, false)]
    public async Task IsPickupWithoutSkill_OneFunction_TellsIfItIsLootWithoutASkill(string type, uint skill, bool expected)
    {
        await Assert.That(Doodad.IsPickupWithoutSkill([new DoodadFunc { FuncType = type, SkillId = skill }])).IsEqualTo(expected);
    }

    [Test]
    public async Task IsPickupWithoutSkill_OtherFunctionsOrNone_IsFalse()
    {
        List<DoodadFunc> mixed = [new DoodadFunc { FuncType = "DoodadFuncLootItem" }, new DoodadFunc { FuncType = "DoodadFuncFakeUse" }];

        await Assert.That(Doodad.IsPickupWithoutSkill(mixed)).IsFalse();
        await Assert.That(Doodad.IsPickupWithoutSkill([])).IsFalse();
    }
}
