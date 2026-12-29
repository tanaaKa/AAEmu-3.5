using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Units.Static;

namespace AAEmu.Game.Models.Game.Char;

public partial class Character
{
    private readonly Lock _resurrectionLock = new();
    private (int Hp, int Mp)? _resurrectionOffer;
    private bool _resurrectionInProgress;
    private bool _deathInProgress;
    private bool _arenaAutoResurrection;
    private bool ArenaControlsResurrection => _arenaAutoResurrection && CurrentInstantGame != null;

    internal void OfferResurrection(SkillCaster source, int hpPercent, int mpPercent)
    {
        lock (_resurrectionLock)
        {
            if (!IsDead || _resurrectionInProgress || ArenaControlsResurrection)
                return;

            _resurrectionOffer = (Math.Clamp(hpPercent, 0, 100), Math.Clamp(mpPercent, 0, 100));
            SendPacket(new SCNotifyResurrectionPacket(source));
        }
    }

    /// <summary>The health in percent a revive somebody cast would give back, 0 when nobody did</summary>
    internal int OfferedReviveHealth
    {
        get
        {
            lock (_resurrectionLock)
                return _resurrectionOffer?.Hp ?? 0;
        }
    }

    internal bool TryBeginResurrection(bool inPlace, out (int Hp, int Mp) recovery)
    {
        recovery = default;
        lock (_resurrectionLock)
        {
            if (!IsDead || _deathInProgress || _resurrectionInProgress || ArenaControlsResurrection)
                return false;
            if (!inPlace && RezWaitDuration > 0 &&
                DateTime.UtcNow - DeadTime < TimeSpan.FromMilliseconds(RezWaitDuration))
                return false;

            recovery = inPlace ? _resurrectionOffer ?? (1, 1) : (10, 10);
            _resurrectionInProgress = true;
            return true;
        }
    }

    /// <summary>
    /// Puts a character that was killed on the run back on its feet, as nobody stands trial dead
    /// </summary>
    internal void ReviveForCourt()
    {
        if (!TryBeginResurrection(true, out _))
            return;

        try
        {
            DiedInPvp = false;
            DiedInPvpWarZone = false;
            Hp = Math.Max(1, MaxHp / 10);
            Mp = Math.Max(1, MaxMp / 10);
            var place = Transform.World;
            BroadcastPacket(new SCCharacterResurrectedPacket(ObjId, place.Position.X, place.Position.Y, place.Position.Z, place.Rotation.Z), true);
            BroadcastPacket(new SCUnitPointsPacket(ObjId, Hp, Mp, HighAbilityRsc), true);
            PostUpdateCurrentHp(this, 0, Hp, KillReason.Unknown);
            IsUnderWater = false;
            Breath = LungCapacity;
        }
        finally
        {
            EndResurrection(true);
        }
    }

    internal void EndResurrection(bool restoredVitals)
    {
        lock (_resurrectionLock)
        {
            if (restoredVitals)
                _resurrectionOffer = null;
            _resurrectionInProgress = false;
        }
    }
}
