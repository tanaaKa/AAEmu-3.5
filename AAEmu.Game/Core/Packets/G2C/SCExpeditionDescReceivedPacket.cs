using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Models.Game.Expeditions;

namespace AAEmu.Game.Core.Packets.G2C;

/// <summary>
/// Level, experience, message and war record of the guild for its members.
/// The layout is the one the 3.0 and 5.0 branches share.
/// </summary>
public class SCExpeditionDescReceivedPacket(Expedition expedition)
    : GamePacket(SCOffsets.SCExpeditionDescReceivedPacket, 5)
{
    public override PacketStream Write(PacketStream stream)
    {
        var progress = expedition.Progress;

        stream.Write(expedition);
        stream.Write(progress.Level);
        stream.Write(progress.Exp);
        stream.Write(expedition.ProtectTime); // protectDate
        stream.Write(0u);                     // warDeposit
        stream.Write(progress.DailyExpOn(DateTime.UtcNow));
        stream.Write(progress.UpdatedAt);     // lastExpUpdateTime
        stream.Write(false);                  // isLevelUpdate
        stream.Write((short)0);               // interest
        stream.Write("");                     // motdTitle
        stream.Write("");                     // motdContent
        stream.Write(0u);                     // win
        stream.Write(0u);                     // lose
        stream.Write(0u);                     // draw
        stream.Write(0u);                     // type
        stream.Write(0u);                     // type
        return stream;
    }
}
