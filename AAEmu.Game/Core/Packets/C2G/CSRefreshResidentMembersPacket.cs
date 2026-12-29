using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.C2G;

/// <summary>
/// Asks for a page of the resident list
/// </summary>
public class CSRefreshResidentMembersPacket() : GamePacket(CSOffsets.CSRefreshResidentMembersPacket, 5)
{
    private const int MaxStartIndex = 100000;

    public override void Read(PacketStream stream)
    {
        var zoneGroupId = stream.ReadUInt16();
        var body = stream.ReadBytes(stream.LeftBytes);
        var (withOffline, startIndex) = ParseFilter(body);

        Logger.Debug($"[RESIDENT] members of zone group {zoneGroupId}, filter {Convert.ToHexString(body)}");
        ResidentManager.Instance.SendMembers(Connection.ActiveChar, zoneGroupId, withOffline, startIndex);
    }

    /// <summary>
    /// The order of the filter was read from the interface of the client. The whole list from the start is a safe answer to anything else.
    /// </summary>
    internal static (bool WithOffline, int StartIndex) ParseFilter(byte[] body)
    {
        // The encryption leaves random bytes behind the packet
        if (body.Length < 5 || body[0] > 1)
            return (true, 1);

        var startIndex = BitConverter.ToInt32(body, 1);
        return startIndex is >= 1 and <= MaxStartIndex ? (body[0] == 1, startIndex) : (true, 1);
    }
}
