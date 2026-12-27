using System.Numerics;
using AAEmu.Game.Models.Game.Bots;
using AAEmu.Game.Models.Game.DoodadObj.Static;
using AAEmu.Game.Models.Game.Models;
using AAEmu.Game.Models.Game.Units.Movements;
using AAEmu.Game.Physics.Hulls;
using AAEmu.Geometry;

namespace AAEmu.UnitTests.Game.Models.Game.Bots;

public class BotRowerTests
{
    private static readonly Vector3 s_start = new(100f, 100f, 100f);

    [Test]
    public async Task OpenWater_SeaAllTheWay_IsAsMuchAsAskedFor()
    {
        var water = BotRowerRules.OpenWater((_, _) => true, s_start, new Vector3(600f, 100f, 100f), 80f);

        await Assert.That(water).IsEqualTo(80f);
    }

    [Test]
    public async Task OpenWater_GoalIsNear_EndsAtTheGoal()
    {
        var water = BotRowerRules.OpenWater((_, _) => true, s_start, new Vector3(130f, 140f, 100f), 80f);

        await Assert.That(water).IsEqualTo(50f);
    }

    [Test]
    public async Task OpenWater_IslandOnTheWay_EndsInFrontOfIt()
    {
        var water = BotRowerRules.OpenWater((x, _) => x < 141f, s_start, new Vector3(600f, 100f, 100f), 80f);

        await Assert.That(water).IsEqualTo(40f);
    }

    [Test]
    public async Task OpenWater_NoWaterOrNoWay_IsNothing()
    {
        await Assert.That(BotRowerRules.OpenWater((_, _) => false, s_start, new Vector3(600f, 100f, 100f), 80f)).IsEqualTo(0f);
        await Assert.That(BotRowerRules.OpenWater((_, _) => true, s_start, s_start, 80f)).IsEqualTo(0f);
    }

    [Test]
    public async Task WaterNeeded_LeaderInABoat_IsLessThanForATripOfItsOwn()
    {
        await Assert.That(BotRowerRules.WaterNeeded(30f, true, 80f)).IsEqualTo(20f);
        await Assert.That(BotRowerRules.WaterNeeded(30f, false, 80f)).IsNull();
        await Assert.That(BotRowerRules.WaterNeeded(300f, false, 80f)).IsEqualTo(80f);
        await Assert.That(BotRowerRules.WaterNeeded(10f, true, 80f)).IsNull();
    }

    [Test]
    public async Task FollowSpeed_CloseBehindAndFarBehind_SlowsDownAndCatchesUp()
    {
        await Assert.That(BotRowerRules.FollowSpeed(6.4f, 0f)).IsEqualTo(0f);
        await Assert.That(BotRowerRules.FollowSpeed(6.4f, 4f)).IsEqualTo(2f);
        await Assert.That(BotRowerRules.FollowSpeed(6.4f, 50f)).IsEqualTo(6.4f);
    }

    [Test]
    [Arguments(AttachPointKind.Passenger0, 14915u, true)]
    [Arguments(AttachPointKind.Driver, 14916u, false)]
    [Arguments(AttachPointKind.Cannon0, 14915u, false)]
    [Arguments(AttachPointKind.Passenger0, 0u, false)]
    public async Task IsPassengerSeat_PlacesOnABoat_OnlyPassengersSit(AttachPointKind point, uint skillId, bool expected)
    {
        await Assert.That(BotRowerRules.IsPassengerSeat(point, skillId)).IsEqualTo(expected);
    }

    /// <summary>
    /// The steering rules were made for a slow clipper, a rowboat turns much harder. The numbers are those of the rowboat's ship model.
    /// </summary>
    [Test]
    [Arguments(260, 90f)]
    [Arguments(500, 90f)]
    [Arguments(500, 180f)]
    [Arguments(1000, 90f)]
    public async Task Steering_RowboatThatPointsElsewhere_GetsToItsGoalFasterThanASwimmer(int decisionMs, float offCourseDeg)
    {
        const float Distance = 200f;
        var model = new ShipModelV1
        {
            Velocity = 6.4f, ReverseVelocity = 3.5f, Accel = 1f, ReverseAccel = 1f, AccelExponent = 0.1f, HaltRate = 1f,
            TurnAccel = 9.9f, SteerVel = 6f, MaxRpmSec = 2f, MinRpmSec = 1f, WaterDensity = 0.7f, WaterResistance = 1f,
            Mass = 800f, MassBoxSizeX = 1f, MassBoxSizeY = 3f, MassBoxSizeZ = 0.5f, KeelHeight = 0.6f, KeelLength = 3.3f
        };
        using var hulls = new FittedHullPhysics(_ => null, useAuthoredDrive: true);
        hulls.Add(1, 1, model, model.Mass);
        hulls.Seed(1, new ShipMoveType { X = 1000f, Y = 1000f, Z = 99.6f }, 100f, 0);
        hulls.SetEnvironment(1, true, 100f, null);
        hulls.SetBuoyancy(1, HullBuoyancy.FromTube(0.6f, 3f, 1f)!, model.WaterDensity,
            new GeometryBounds(new Vector3(-1f, -3f, -0.5f), new Vector3(1f, 3f, 0.7f)));
        hulls.Activate(1, 0);
        hulls.SetMovementModifiers(1, 1f, 1f, new ShipDriveAttributes(1f, 1f, 0f, 0f, true, true));

        // The bow points along the y axis at first
        var angle = (90f + offCourseDeg) * MathF.PI / 180f;
        var goal = new Vector2(1000f + Distance * MathF.Cos(angle), 1000f + Distance * MathF.Sin(angle));
        var left = Distance;
        float? lastHeading = null;
        var ms = 0;
        for (; ms < Distance / 3f * 1000f && left > 10f; ms += 20)
        {
            if (ms % decisionMs == 0)
            {
                var pose = hulls.Pose(1);
                var bow = Vector3.Transform(Vector3.UnitY, pose.Rotation);
                var heading = MathF.Atan2(bow.Y, bow.X) * 180f / MathF.PI;
                var turn = lastHeading is { } last ? MathF.IEEERemainder(heading - last, 360f) / (decisionMs / 1000f) : 0f;
                lastHeading = heading;
                var way = goal - new Vector2((float)pose.X, (float)pose.Y);
                left = way.Length();
                var offCourse = MathF.IEEERemainder(MathF.Atan2(way.Y, way.X) * 180f / MathF.PI - heading, 360f);
                var speed = pose.Velocity.X * bow.X + pose.Velocity.Y * bow.Y;
                var wanted = BotSailorRules.WantedSpeed(offCourse, left, false, model.Velocity);
                hulls.SetHelm(1, BotSailorRules.Throttle(speed, wanted) / 127f, BotSailorRules.Rudder(offCourse, turn) / 127f, ms);
            }

            hulls.Advance([1u], ms, _ => model.Mass);
        }

        await Assert.That(left).IsLessThanOrEqualTo(10f);
    }
}
