using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.C2G;

/// <summary>
/// Asks what a guild war against the guild of the targeted player costs
/// </summary>
public class CSFactionGetDeclarationMoneyPacket() : GamePacket(CSOffsets.CSFactionGetDeclarationMoneyPacket, 5)
{
    public override void Read(PacketStream stream)
    {
        var targetObjId = stream.ReadBc();

        Logger.Debug($"FactionGetDeclarationMoney, {Connection.ActiveChar?.Name}");
        ExpeditionWars.Instance.SendFee(Connection.ActiveChar, targetObjId);
    }
}
