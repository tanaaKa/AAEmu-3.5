using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.C2G;

/// <summary>
/// The leader ends the protection of the guild from wars
/// </summary>
public class CSFactionCancelProtectionPacket() : GamePacket(CSOffsets.CSFactionCancelProtectionPacket, 5)
{
    public override void Read(PacketStream stream)
    {
        // What it holds is unknown and not needed

        Logger.Debug($"FactionCancelProtection, {Connection.ActiveChar?.Name}");
        ExpeditionWars.Instance.CancelProtection(Connection.ActiveChar);
    }
}
