using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;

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

        // TODO: The recruitment board does not exist on the server yet, the window of the client stays empty
        Logger.Debug("GetExpeditionMyRecruitments, My: {0}, Page: {1}, Interests: {2}, Level: {3}-{4}, Name: {5}, Sort: {6}",
            my, page, interests, levelFrom, levelTo, name, sortType);
    }
}
