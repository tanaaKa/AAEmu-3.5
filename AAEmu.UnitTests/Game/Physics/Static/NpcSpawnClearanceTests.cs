using AAEmu.Game.Physics.Static;

namespace AAEmu.UnitTests.Game.Physics.Static;

public sealed class NpcSpawnClearanceTests
{
    [Test]
    public async Task ClearanceMetres_MatchesZonesTerrainFloor()
    {
        var clearanceMetres = NpcGroundResolver.ClearanceMetres;
        await Assert.That(clearanceMetres).IsEqualTo(0.4f);
    }
}