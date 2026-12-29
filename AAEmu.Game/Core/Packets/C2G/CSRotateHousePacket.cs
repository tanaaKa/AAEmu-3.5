using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.C2G;

/// <summary>
/// Turns a house on its plot
/// </summary>
public class CSRotateHousePacket() : GamePacket(CSOffsets.CSRotateHousePacket, 5)
{
    public override void Read(PacketStream stream)
    {
        var objId = stream.ReadBc();
        var zRot = stream.ReadSingle();
        var height = stream.ReadSingle();

        Logger.Debug($"RotateHouse, ObjId: {objId}, zRot: {zRot}, height: {height}");
        HousingManager.Instance.RotateHouse(Connection.ActiveChar, objId, zRot);
    }
}
