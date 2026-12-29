using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.C2G;

/// <summary>
/// Fires the Judging Shot, whose cannons do not exist in the world
/// </summary>
public class CSResidentFireNuonsArrowPacket() : GamePacket(CSOffsets.CSResidentFireNuonsArrowPacket, 5)
{
    public override void Read(PacketStream stream)
    {
        var body = stream.ReadBytes(stream.LeftBytes);
        Logger.Info($"[RESIDENT] {Connection.ActiveChar.Name} fires the Judging Shot, body {Convert.ToHexString(body)}");
    }
}
