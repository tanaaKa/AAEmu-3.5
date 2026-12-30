using System.Numerics;
using System.Reflection;
using AAEmu.Commons.Network;
using AAEmu.Commons.Utils;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Network.Connections;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models;
using AAEmu.Game.Models.Game.Bots;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Crime;
using AAEmu.Game.Models.Game.DoodadObj;
using AAEmu.Game.Models.Game.DoodadObj.Static;

namespace AAEmu.UnitTests.Game.Models.Game.Crime;

[NotInParallel]
public class TrialRulesTests
{
    private static readonly FieldInfo s_positionChecks =
        typeof(Singleton<SusManager>).GetField("s_instance", BindingFlags.Static | BindingFlags.NonPublic)!;

    private object _previousPositionChecks;
    private bool _previousDebugInfo;

    [Before(Test)]
    public void Setup()
    {
        _previousPositionChecks = s_positionChecks.GetValue(null);
        _previousDebugInfo = AppConfiguration.Instance.DebugInfo;
        s_positionChecks.SetValue(null, new SusManager(new WorldManager(null, null, null, null, null)));
        AppConfiguration.Instance.DebugInfo = false;
    }

    [After(Test)]
    public void TearDown()
    {
        s_positionChecks.SetValue(null, _previousPositionChecks);
        AppConfiguration.Instance.DebugInfo = _previousDebugInfo;
    }

    [Test]
    public async Task SeatOf_JurySeats_FiveForEachOfFourCourts()
    {
        await Assert.That(TrialManager.SeatOf(4937)).IsEqualTo((1u, 1));
        await Assert.That(TrialManager.SeatOf(4941)).IsEqualTo((1u, 5));
        await Assert.That(TrialManager.SeatOf(4942)).IsEqualTo((2u, 1));
        await Assert.That(TrialManager.SeatOf(4956)).IsEqualTo((4u, 5));
    }

    [Test]
    public async Task SeatOf_PewsAndOtherDoodads_NoJurySeat()
    {
        await Assert.That(TrialManager.SeatOf(5137)).IsEqualTo((1u, 0));
        await Assert.That(TrialManager.SeatOf(5140)).IsEqualTo((4u, 0));
        await Assert.That(TrialManager.SeatOf(4936)).IsEqualTo((0u, 0));
        await Assert.That(TrialManager.SeatOf(4957)).IsEqualTo((0u, 0));
    }

    [Test]
    public async Task ClientSeat_EveryJurySeat_IsTheOneInTheTableOfTheClient()
    {
        // The client has ten seats for the west and ten for the east, five for each court
        for (var templateId = 4937u; templateId <= 4956; templateId++)
        {
            var (courtRoomId, seatId) = TrialManager.SeatOf(templateId);
            var courtRoom = new TrialCourtRoom { Id = courtRoomId, Region = courtRoomId <= 2 ? CourtRoomRegion.Nuian : CourtRoomRegion.Haranyan };
            var first = courtRoom.IsWest ? 4937 : 4947;

            await Assert.That(first + courtRoom.ClientId * 5 + seatId - 1).IsEqualTo((int)templateId);
        }
    }

    [Test]
    public async Task SeatJuror_AfterArrival_AsksTheClientWithItsOwnNumbers()
    {
        var (trial, box, sent) = Seated(4, 5);
        box.JuryMember.DisabledSetPosition = true;
        trial.SeatJuror(box);
        await Assert.That(sent).IsEmpty();

        box.JuryMember.DisabledSetPosition = false;
        trial.SeatJuror(box);
        await Assert.That(sent.Count).IsEqualTo(1);
        var body = new PacketStream();
        ((GamePacket)sent[0]).Write(body);
        await Assert.That(sent[0]).IsTypeOf<SCJuryBeSeatedPacket>();
        await Assert.That(body.ReadBoolean()).IsFalse();
        await Assert.That(body.ReadUInt32()).IsEqualTo(77u);
        await Assert.That(body.ReadInt32()).IsEqualTo(1);
        await Assert.That(body.ReadInt32()).IsEqualTo(4);
    }

    [Test]
    public async Task SeatJuror_WhoSatOnce_MayGetUp()
    {
        var (trial, box, sent) = Seated(1, 1);
        var juror = box.JuryMember;
        await Assert.That(box.Seat.Seat.LoadPassenger(juror, box.Seat.ObjId, 1)).IsEqualTo(0);
        juror.Bonding = new BondDoodad(box.Seat, AttachPointKind.Passenger0, BondKind.BondChairSingle, 1, 0);
        trial.SeatJuror(box);
        await Assert.That(box.Seat.Seat.HasFreeSeat(box.Seat.ObjId)).IsFalse();

        juror.LeaveSeat();
        await Assert.That(juror.Bonding).IsNull();
        await Assert.That(box.Seat.Seat.HasFreeSeat(box.Seat.ObjId)).IsTrue();

        sent.Clear();
        trial.SeatJuror(box);
        await Assert.That(sent).IsEmpty();
    }

    [Test]
    [Arguments(0, 0, 0, 0, true)] // Nobody there yet
    [Arguments(1, 5, 0, 3, false)] // Every seat taken
    [Arguments(6, 3, 0, 3, false)] // All bots there and no player called
    [Arguments(6, 3, 1, 3, true)] // A player has not answered yet
    [Arguments(31, 3, 1, 3, false)] // The player let the call run out
    [Arguments(6, 1, 0, 1, true)] // More bots may come
    [Arguments(21, 1, 0, 1, false)] // No more bots came
    public async Task IsWorthWaiting_OnlyForThoseWhoMayStillCome(int waited, int seated, int undecided, int seatedBots, bool expected)
    {
        var waiting = TrialManager.IsWorthWaiting(TimeSpan.FromSeconds(waited), seated, 5, undecided, TimeSpan.FromSeconds(30), seatedBots, 3);

        await Assert.That(waiting).IsEqualTo(expected);
    }

    [Test]
    public async Task ReturnPoint_IsNeverBelowTheOldPlace()
    {
        var place = new Vector3(100f, 200f, 145.7f);
        var landing = TrialManager.ReturnPoint(place);

        await Assert.That(landing.X).IsEqualTo(place.X);
        await Assert.That(landing.Y).IsEqualTo(place.Y);
        await Assert.That(landing.Z).IsGreaterThan(place.Z).And.IsLessThan(place.Z + 1f);
    }

    private static (TrialData Trial, TrialJuryBox Box, List<object> Sent) Seated(uint courtRoomId, int seat)
    {
        var sent = new List<object>();
        var juror = new Character(null) { Id = 5, ObjId = 50, IsOnline = true };
        juror.Connection = new GameConnection(new BotSession { SkipEncoding = true, PacketObserver = sent.Add }) { ActiveChar = juror };
        var courtRoom = new TrialCourtRoom { Id = courtRoomId, Region = courtRoomId <= 2 ? CourtRoomRegion.Nuian : CourtRoomRegion.Haranyan };
        var box = new TrialJuryBox { CourtRoom = courtRoom, Seat = new Doodad { ObjId = 60 }, SeatId = seat - 1, JuryMember = juror, SelectedSentence = -1 };
        var trial = new TrialData { Id = 77, CourtRoom = courtRoom, Step = TrialStep.AwaitingJurySummons };
        trial.Jury.Add(box.SeatId, box);
        return (trial, box, sent);
    }

    [Test]
    public async Task LimitJailTime_TakesTheLowerLimitThatIsSet()
    {
        await Assert.That(TrialData.LimitJailTime(1320, 180, 0)).IsEqualTo(180);
        await Assert.That(TrialData.LimitJailTime(1320, 180, 30)).IsEqualTo(30);
        await Assert.That(TrialData.LimitJailTime(1320, 0, 0)).IsEqualTo(1320);
        await Assert.That(TrialData.LimitJailTime(12, 180, 30)).IsEqualTo(12);
    }
}
