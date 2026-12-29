using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Skills;

namespace AAEmu.Game.Core.Packets.C2G;

/// <summary>
/// 0x187: the 3.5 client uses this opcode (not 0xFFF) to enter the beauty salon UI.
/// </summary>
public class CSBeautyShopBypassPacket() : GamePacket(CSOffsets.CSBeautyShopBypassPacket, 5)
{
    public override void Read(PacketStream stream)
    {
        // The same button window offers the salon and the gender change
        var changesGender = stream.LeftBytes > 0 && stream.ReadBoolean();
        Logger.Debug("BeautyShopBypass, gender change {0}", changesGender);
        if (changesGender)
        {
            GenderChange.Apply(Connection.ActiveChar);
            return;
        }

        Connection.ActiveChar.SendPacket(new SCToggleBeautyshopResponsePacket(1));
        Connection.ActiveChar.Buffs.AddBuff((uint)BuffConstants.InBeautySalon, Connection.ActiveChar);
    }
}
