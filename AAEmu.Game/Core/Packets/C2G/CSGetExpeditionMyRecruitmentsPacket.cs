using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Models.Game.Expeditions;

namespace AAEmu.Game.Core.Packets.C2G;

public class CSGetExpeditionMyRecruitmentsPacket() : GamePacket(CSOffsets.CSGetExpeditionMyRecruitmentsPacket, 5)
{
    public override void Read(PacketStream stream)
    {
        var my = stream.ReadBoolean();
        var page = stream.ReadUInt16();
        var interests = stream.ReadUInt16();
        var levelFrom = stream.ReadUInt32();
        var levelTo = stream.ReadUInt32();
        var name = stream.ReadString();
        var sortType = stream.ReadByte();

        Logger.Debug("GetExpeditionMyRecruitments, My: {0}, Page: {1}, Interests: {2}, Level: {3}-{4}, Name: {5}, Sort: {6}",
            my, page, interests, levelFrom, levelTo, name, sortType);
        ExpeditionBoard.Instance.SendBoard(Connection.ActiveChar, new ExpeditionBoardQuery(my, page, interests, levelFrom, levelTo, name, sortType));
    }
}
