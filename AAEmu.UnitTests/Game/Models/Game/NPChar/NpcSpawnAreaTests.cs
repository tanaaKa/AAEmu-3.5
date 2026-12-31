using AAEmu.Game.Models.Game.NPChar;
using AAEmu.Game.Models.Game.World.Transform;

namespace AAEmu.UnitTests.Game.Models.Game.NPChar;

public class NpcSpawnAreaTests
{
    private static NpcSpawner Place(uint npcId, float x) =>
        new() { UnitId = npcId, Position = new WorldSpawnPosition { X = x, Y = 20f, Z = 30f } };

    private static NpcSpawnerTemplate Template(uint id, uint population, params (uint Npc, float Weight)[] members) => new()
    {
        Id = id,
        Name = "",
        Comment = "",
        ActivationState = true,
        MaxPopulation = population,
        Npcs = members.Select(m => new NpcSpawnerNpc(id, m.Npc) { Weight = m.Weight }).ToList()
    };

    [Test]
    public async Task MakeAreas_KindsOnOnePoint_ShareThePopulationOfTheirSpawner()
    {
        var spider = Place(1845, 10f);
        var robber = Place(696, 10f);
        var swindler = Place(697, 10f);
        var alone = Place(1845, 50f);

        var count = NpcSpawnArea.MakeAreas([spider, robber, swindler, alone],
            [Template(4176, 6, (1845, 2f), (696, 1f), (697, 1f)), Template(675, 1, (696, 1f))]);

        await Assert.That(count).IsEqualTo(1);
        await Assert.That(spider.Template.MaxPopulation).IsEqualTo(3u);
        await Assert.That(robber.Template.MaxPopulation + swindler.Template.MaxPopulation).IsEqualTo(3u);
        await Assert.That(spider.NpcSpawnerIds).IsEquivalentTo(new[] { 4176u });
        await Assert.That(spider.SpawnableNpcs.Single().MemberId).IsEqualTo(1845u);
        await Assert.That(robber.Area).IsSameReferenceAs(spider.Area);
        await Assert.That(alone.Area).IsNull();
        await Assert.That(alone.Template).IsNull();
    }

    [Test]
    public async Task MakeAreas_LoneKindWithAnAreaSpawner_WaitsForTheGround()
    {
        var wolf = Place(2311, 10f);
        var owl = Place(4628, 50f);

        var count = NpcSpawnArea.MakeAreas([wolf, owl], [Template(4509, 10, (2311, 1f)), Template(4527, 6, (2311, 1f))]);

        await Assert.That(count).IsEqualTo(0);
        await Assert.That(wolf.Area).IsNull();
        await Assert.That(wolf.AreaIfHanging.Id).IsEqualTo(4527u);
        await Assert.That(owl.AreaIfHanging).IsNull();
    }

    [Test]
    [Arguments(0.4f, false)]
    [Arguments(3f, true)]
    [Arguments(40f, false)]
    public async Task IsHanging_OnlyAFewMetresAboveTheGround(float height, bool hangs) =>
        await Assert.That(NpcSpawnArea.IsHanging(height)).IsEqualTo(hangs);

    /// <summary>
    /// Both places of the Floodplains Crayfish and the borders of the rule
    /// </summary>
    [Test]
    [Arguments(101.8f, 113.5f, 113.5f, true)]
    [Arguments(99.9f, 104.2f, 104.2f, true)]
    [Arguments(100f, 102f, 102f, false)]
    [Arguments(100f, 140f, 140f, false)]
    [Arguments(100f, 108f, 99f, false)]
    [Arguments(100f, 95f, 95f, false)]
    public async Task IsInsideHill_OnlyInTheGroundAndWithoutAFloor(float height, float ground, float floor, bool isInside) =>
        await Assert.That(NpcSpawnArea.IsInsideHill(height, ground, floor)).IsEqualTo(isInside);

    [Test]
    public async Task MakeAreas_NoSpawnerForTheseKinds_LeavesThemAlone()
    {
        var one = Place(1, 10f);
        var two = Place(2, 10f);
        var switchedOff = Template(8, 6, (1, 1f), (2, 1f));
        switchedOff.ActivationState = false;

        var count = NpcSpawnArea.MakeAreas([one, two], [Template(7, 6, (1, 1f), (3, 1f)), switchedOff]);

        await Assert.That(count).IsEqualTo(0);
        await Assert.That(one.Area).IsNull();
    }

    [Test]
    [Arguments(2u, 2)]
    [Arguments(6u, 6)]
    [Arguments(72u, NpcSpawnArea.MostMonsters)]
    public async Task Share_EveryKindGetsOne_AndTheTotalIsLimited(uint population, int expected)
    {
        var shares = NpcSpawnArea.Share(Template(1, population, (1, 9f), (2, 0.1f)));

        await Assert.That(shares.Values.Sum()).IsEqualTo(expected);
        await Assert.That(shares[2]).IsGreaterThanOrEqualTo(1);
        await Assert.That(shares[1]).IsGreaterThanOrEqualTo(shares[2]);
    }

    [Test]
    public async Task MakeAreas_NeighboursShareTheSpaceBetweenThem()
    {
        var places = new[] { Place(668, 0f), Place(678, 0f), Place(668, 50f), Place(678, 50f), Place(668, 900f), Place(678, 900f) };

        NpcSpawnArea.MakeAreas(places, [Template(4174, 6, (668, 0.7f), (678, 0.3f))]);

        await Assert.That(places[0].Area.Radius).IsEqualTo(25f);
        await Assert.That(places[2].Area.Radius).IsEqualTo(25f);
        await Assert.That(places[4].Area.Radius).IsEqualTo(NpcSpawnArea.WidestRadius);
        await Assert.That(NpcSpawnArea.RadiusFor(9, 4f)).IsEqualTo(15f);
    }

    [Test]
    public async Task IsReachable_CliffsAndOtherStoreys_AreNot()
    {
        await Assert.That(NpcSpawnArea.IsReachable(4f, 10f, true)).IsTrue();
        await Assert.That(NpcSpawnArea.IsReachable(-12f, 10f, true)).IsFalse();
        await Assert.That(NpcSpawnArea.IsReachable(4f, 10f, false)).IsFalse();
    }
}
