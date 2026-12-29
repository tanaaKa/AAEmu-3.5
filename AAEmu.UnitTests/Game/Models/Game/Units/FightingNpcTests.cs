using AAEmu.Game.Models.Game.NPChar;
using AAEmu.Game.Models.Game.Units;

namespace AAEmu.UnitTests.Game.Models.Game.Units;

public class FightingNpcTests
{
    private const uint AttackerObjId = 77;

    [Test]
    [Arguments(true, false, true)]
    [Arguments(false, true, true)]
    [Arguments(false, false, false)]
    public async Task IsFightingNpc_GuardOrPeacefulNpc_FollowsItsBehavior(bool attacksOnSight, bool fightsAttacker, bool expected)
    {
        var npc = new Npc { Template = new NpcTemplate { Aggression = attacksOnSight } };
        if (fightsAttacker)
            npc.AggroTable.TryAdd(AttackerObjId, new Aggro(new Unit { ObjId = AttackerObjId }));

        await Assert.That(BaseUnit.IsFightingNpc(npc, AttackerObjId)).IsEqualTo(expected);
    }

    [Test]
    public async Task IsFightingNpc_OtherUnit_KeepsTheProtection()
    {
        await Assert.That(BaseUnit.IsFightingNpc(new Unit(), AttackerObjId)).IsFalse();
    }
}
