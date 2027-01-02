using System.Numerics;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Models.Game.Units.Movements;
using AAEmu.Game.Models.StaticValues;

namespace AAEmu.Game.Models.Game.Units;

/// <summary>
/// What the client of the owner reports about the pet. That client moves the pet itself outside of fights.
/// Do not correct that with a blink packet. In game the owner jumped back to the place of the fight while those were sent.
/// </summary>
public sealed partial class Mate
{
    private readonly Lock _viewLock = new();
    private uint _clientTime;
    private DateTime _clientTimeAt;
    private int _viewReports;
    private float _viewDistance;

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
                _viewDistance = MathF.Max(_viewDistance, Vector3.Distance(new Vector3(move.X, move.Y, move.Z), Transform.World.Position));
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
            _viewReports = 0;
            _viewDistance = 0f;
        }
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
            Logger.Info($"Pet {Name} ({ObjId}) of {owner.Name} ends its fight, skills used: {DescribeUsedSkills()}, movements from the client meanwhile: {_viewReports}, farthest from its real place there: {_viewDistance:F1} m");
    }
}
