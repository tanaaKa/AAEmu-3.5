using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Models;

namespace AAEmu.Game.Core.Packets.G2C;

public class SCAccountInfoPacket(int payMethod, int payLocation, DateTime payStart, DateTime payEnd, long realPayTime)
    : GamePacket(SCOffsets.SCAccountInfoPacket, 5)
{
    private readonly int _buyPremiumCount = 0;

    public SCAccountInfoPacket(AccountPayment payment)
        : this((int)payment.Method, payment.Location, payment.StartTime, payment.EndTime, payment.RemainingSeconds)
    {
    }

    public override PacketStream Write(PacketStream stream)
    {
        stream.Write(payMethod);
        stream.Write(payLocation);
        stream.Write(payStart);
        stream.Write(payEnd);
        stream.Write(realPayTime); // seconds of paid time left, 0 is an account whose time has run out
        stream.Write(_buyPremiumCount);
        return stream;
    }
}
