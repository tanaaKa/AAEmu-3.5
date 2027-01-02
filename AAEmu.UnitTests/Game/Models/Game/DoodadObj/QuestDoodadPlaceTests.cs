using AAEmu.Commons.Utils;
using AAEmu.Game.Models.Game.DoodadObj;

namespace AAEmu.UnitTests.Game.Models.Game.DoodadObj;

public class QuestDoodadPlaceTests
{
    /// <summary>
    /// Single quest objects with the middle of the circle that the map of the 3.5 client shows for their quest.
    /// </summary>
    [Test]
    [Arguments(1503u, 8800.25f, 7847.71f, 202.1f)] // Calamitous Curiosity
    [Arguments(4381u, 10437.57f, 10919.16f, 217.2f)] // The Secret Still
    [Arguments(5892u, 27328.5f, 5995.71f, 444.2f)] // Free the Shimmering Skyfin
    public async Task SpawnFile_QuestObject_StandsInTheCircleOfItsQuest(uint doodadId, float x, float y, float ground)
    {
        var contents = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Data", "Worlds", "main_world", "doodad_spawns.json"));
        await Assert.That(JsonHelper.TryDeserializeObject(contents, out List<DoodadSpawner> spawners, out _)).IsTrue();

        var places = spawners.Where(spawner => spawner.UnitId == doodadId).ToList();

        await Assert.That(places.Count).IsEqualTo(1);
        await Assert.That(places[0].Position.X).IsEqualTo(x).Within(5f);
        await Assert.That(places[0].Position.Y).IsEqualTo(y).Within(5f);
        await Assert.That(places[0].Position.Z).IsEqualTo(ground).Within(0.5f);
    }
}
