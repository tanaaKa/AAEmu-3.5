using System.Numerics;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.Units.Movements;
using AAEmu.Game.Models.StaticValues;

namespace AAEmu.Game.Models.Game.Units;

/// <summary>
/// What the client of the owner shows of the pet. That client moves the pet itself outside of fights,
/// so during a fight it has to be told where the server has led it.
/// </summary>
public sealed partial class Mate
{
    /// <summary>How far the owner may see the pet from its real place</summary>
    private const float ViewTolerance = 2.5f;

    private static readonly TimeSpan s_viewInterval = TimeSpan.FromMilliseconds(500);

    private readonly Lock _viewLock = new();
    private uint _clientTime;
    private DateTime _clientTimeAt;
    private Vector3? _shownPlace;
    private DateTime _nextViewCorrection;
    private int _viewCorrections;
    private int _viewReports;

    /// <summary>
    /// Takes note of a movement the client of the owner sent for this pet
    /// </summary>
    public void NoteClientMove(UnitMoveType move)
    {
        lock (_viewLock)
        {
            _clientTime = move.Time;
            _clientTimeAt = DateTime.UtcNow;
            _viewReports++;
            // Positions on an object count from that object
            if (!move.Flags.HasFlag(MoveTypeFlags.StandingOnObject) || move.GcId <= 1)
                _shownPlace = new Vector3(move.X, move.Y, move.Z);
        }
    }

    /// <summary>
    /// Time stamp for a movement the server makes. It goes on with the clock of the client that moved the pet before,
    /// a client ignores movements that look older than the last one it knows.
    /// </summary>
    internal uint GetMoveTime(DateTime now)
    {
        lock (_viewLock)
        {
            return _clientTimeAt == default
                ? (uint)(now - now.Date).TotalMilliseconds
                : unchecked(_clientTime + (uint)Math.Max(1d, (now - _clientTimeAt).TotalMilliseconds));
        }
    }

    private void StartWatchingOwnerView()
    {
        lock (_viewLock)
        {
            _shownPlace = Transform.World.Position;
            _nextViewCorrection = DateTime.UtcNow + s_viewInterval;
            _viewCorrections = _viewReports = 0;
        }
    }

    /// <summary>
    /// Places the pet for its owner when the owner still sees it somewhere else
    /// </summary>
    private void CorrectOwnerView(DateTime now)
    {
        if (Transform.Parent != null || GetOwnerCharacter() is not { } owner)
            return;

        var place = Transform.World.Position;
        lock (_viewLock)
        {
            if (now < _nextViewCorrection || _shownPlace is { } shown && Vector3.Distance(shown, place) <= ViewTolerance)
                return;
            _nextViewCorrection = now + s_viewInterval;
            _shownPlace = place;
            _viewCorrections++;
        }
        owner.SendPacket(new SCBlinkUnitPacket(ObjId, 0f, 0f, place.X, place.Y, place.Z));
    }

    /// <summary>
    /// Takes the pet off furniture and the like it was standing on. It stays on vehicles.
    /// </summary>
    private void LetGoOfObject()
    {
        if (Transform.Parent is { GameObject: not (Slave or Transfer or Shipyard.Shipyard or Gimmicks.Gimmick) })
            Transform.Parent = null;
    }

    private void ReportFight()
    {
        var owner = GetOwnerCharacter();
        if (owner == null || BotManager.IsBot(owner))
            return;

        lock (_viewLock)
            Logger.Info($"Pet {Name} ({ObjId}) of {owner.Name} ends its fight, skills used: {DescribeUsedSkills()}, movements from the client meanwhile: {_viewReports}, places corrected for the owner: {_viewCorrections}");
    }
}
