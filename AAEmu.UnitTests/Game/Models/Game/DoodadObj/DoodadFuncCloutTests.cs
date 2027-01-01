using AAEmu.Game.Models.Game.DoodadObj.Funcs;
using AAEmu.Game.Models.Game.NPChar;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.UnitTests.Utils.Mocks;

namespace AAEmu.UnitTests.Game.Models.Game.DoodadObj;

public class DoodadFuncCloutTests
{
    [Test]
    public async Task GetSheltering_WardOfAnNpc_ReturnsTheNpc()
    {
        var son = new Npc();
        var ward = new DoodadFuncClout { UseOriginSource = true, TargetRelation = SkillTargetRelation.Friendly };

        await Assert.That(ward.GetSheltering(son)).IsSameReferenceAs(son);
    }

    [Test]
    [Arguments(SkillTargetRelation.Any)]
    [Arguments(SkillTargetRelation.Hostile)]
    [Arguments(SkillTargetRelation.Raid)]
    public async Task GetSheltering_AreaForOthers_ReturnsNobody(SkillTargetRelation relation)
    {
        var cloud = new DoodadFuncClout { UseOriginSource = true, TargetRelation = relation };

        await Assert.That(cloud.GetSheltering(new Npc())).IsNull();
    }

    [Test]
    public async Task GetSheltering_AreaWithoutOriginSource_ReturnsNobody()
    {
        var area = new DoodadFuncClout { TargetRelation = SkillTargetRelation.Friendly };

        await Assert.That(area.GetSheltering(new Npc())).IsNull();
    }

    [Test]
    public async Task GetSheltering_AreaOfAPlayer_ReturnsNobody()
    {
        var circle = new DoodadFuncClout { UseOriginSource = true, TargetRelation = SkillTargetRelation.Friendly };

        await Assert.That(circle.GetSheltering(new CharacterMock())).IsNull();
    }
}
