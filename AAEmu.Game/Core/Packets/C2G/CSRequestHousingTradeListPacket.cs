using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.C2G;

/// <summary>
/// Asks for the houses that are for sale in a zone group. The window with all zones sends one of these for every zone group.
/// </summary>
public class CSRequestHousingTradeListPacket() : GamePacket(CSOffsets.CSRequesthousingtradelistPacket, 5)
{
    public ushort ZoneGroupId { get; private set; }

    public override void Read(PacketStream stream)
    {
        ZoneGroupId = stream.ReadUInt16();

        if (Connection.ActiveChar is { } character)
            HousingManager.Instance.SendHousesForSale(character, ZoneGroupId);
    }
}
