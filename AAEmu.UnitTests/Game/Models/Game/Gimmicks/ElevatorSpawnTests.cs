using AAEmu.Commons.Utils;
using AAEmu.Game.Models.Game.Gimmicks;

namespace AAEmu.UnitTests.Game.Models.Game.Gimmicks;

public class ElevatorSpawnTests
{
    /// <summary>
    /// The elevators in the map files of the 3.5 client with their lowest and highest stop. The client finds them by this id.
    /// </summary>
    [Test]
    [Arguments(0x414e8eb3d7a0d950, 261.73f, 294.17f)]
    [Arguments(0x4f16a56a63385752, 730.2f, 749.93f)]
    [Arguments(0x4108f8bd3f4d899e, 169.19f, 201.6f)]
    [Arguments(0x426b5ccf9c17de2a, 133.55f, 165.92f)]
    [Arguments(0x4982988a1c1db2cc, 139.21f, 171.57f)]
    [Arguments(0x408172a263715d2f, 219.9f, 264.25f)]
    [Arguments(0x47cc13b50d01d087, 197.57f, 241.94f)]
    [Arguments(0x481df7d6a12fc2f2, 124.05f, 156.37f)]
    [Arguments(0x4227234ce506afdb, 146.93f, 179.34f)]
    [Arguments(0x4a9ff2e547e8065e, 345.04f, 375.06f)]
    [Arguments(0x48153befa9daaef3, 141.69f, 174.07f)]
    [Arguments(0x4880dfbc97f8778b, 162.69f, 195.04f)]
    [Arguments(0x435c34b4d38f32a3, 122.96f, 155.4f)]
    [Arguments(0x4a49aca7d15c44ac, 114.19f, 146.56f)]
    [Arguments(0x4d7b7a7604de94bf, 181.386f, 247.132f)]
    [Arguments(0x4229feb190097b66, 447.17f, 537.9f)]
    public async Task SpawnFile_ElevatorOfTheClient_IsThereWithItsStops(long entityGuid, float bottom, float top)
    {
        var contents = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Data", "Worlds", "main_world", "gimmick_spawns.json"));
        await Assert.That(JsonHelper.TryDeserializeObject(contents, out List<GimmickSpawner> spawners, out _)).IsTrue();

        var elevator = spawners.SingleOrDefault(spawner => spawner.EntityGuid == entityGuid);

        await Assert.That(elevator).IsNotNull();
        await Assert.That(elevator!.BottomZ).IsEqualTo(bottom);
        await Assert.That(elevator.TopZ).IsEqualTo(top);
    }
}
