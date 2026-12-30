using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.C2G;

/// <summary>
/// The leader puts a notice of the guild on the recruitment board
/// </summary>
public class CSExpeditionRecruitmentAddPacket() : GamePacket(CSOffsets.CSExpeditionRecruitmentAddPacket, 5)
{
    public override void Read(PacketStream stream)
    {
        var interest = stream.ReadUInt16();
        var days = stream.ReadInt32();
        var introduction = stream.ReadString();

        Logger.Debug($"ExpeditionRecruitmentAdd, {Connection.ActiveChar?.Name}");
        ExpeditionBoard.Instance.AddNotice(Connection.ActiveChar, interest, days, introduction);
    }
}
