using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Models.Game.Faction;

namespace AAEmu.Game.Core.Packets.G2C;

public class SCFactionCreatedPacket(
    SystemFaction faction,
    uint ownerObjId,
    (uint memberObjId, uint memberId, string name)[] members)
    : GamePacket(SCOffsets.SCExpeditionCreatedPacket, 5)
{
    /// <summary>The client reads no more founders than this besides the owner</summary>
    public const int MaxMembers = 4;

    public override PacketStream Write(PacketStream stream)
    {
        stream.Write(faction);

        stream.WriteBc(ownerObjId);
        stream.Write((byte)members.Length);
        foreach (var (objId, id, name) in members)
        {
            stream.WriteBc(objId);
            stream.Write(id);
            stream.Write(name);
        }

        return stream;
    }
}
