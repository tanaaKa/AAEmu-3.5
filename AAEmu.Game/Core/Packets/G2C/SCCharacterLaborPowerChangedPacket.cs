using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.G2C;

public class SCCharacterLaborPowerChangedPacket(int amount, int action, int point, byte step)
    : GamePacket(SCOffsets.SCCharacterLaborPowerChangedPacket, 5)
{
    public override PacketStream Write(PacketStream stream)
    {
        stream.Write(amount);
        stream.Write(0); // change of the server labor, which this server does not use
        stream.WritePisc(action, Math.Max(0, point));
        stream.Write(step);
        return stream;
    }
}
