using AAEmu.Game.Models.Game.DoodadObj;
using static AAEmu.Game.Models.Game.DoodadObj.DoodadFuncGroups;

namespace AAEmu.UnitTests.Game.Models.Game.DoodadObj;

public class DoodadSummonGroupTests
{
    private static DoodadFuncGroups Group(uint id, DoodadFuncGroupKind kind) => new() { Id = id, GroupKindId = kind };

    [Test]
    public async Task FindSummonGroup_EmptyStartAndOneUsableGroup_BeginsThere()
    {
        DoodadFuncGroups[] groups = [Group(16405, DoodadFuncGroupKind.Normal), Group(32428, DoodadFuncGroupKind.Start)];

        await Assert.That(Doodad.FindSummonGroup(groups, id => id == 16405)).IsEqualTo(16405u);
        await Assert.That(Doodad.FindSummonGroup(groups, _ => true)).IsEqualTo(32428u);
        await Assert.That(Doodad.FindSummonGroup(groups, _ => false)).IsEqualTo(32428u);
    }

    [Test]
    public async Task FindSummonGroup_SeveralOtherGroups_KeepsTheStart()
    {
        DoodadFuncGroups[] groups = [Group(1, DoodadFuncGroupKind.Start), Group(2, DoodadFuncGroupKind.Normal), Group(3, DoodadFuncGroupKind.Normal)];

        await Assert.That(Doodad.FindSummonGroup(groups, id => id != 1)).IsEqualTo(1u);
    }
}
