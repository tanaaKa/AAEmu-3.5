using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Models.Game.Char;

namespace AAEmu.Game.Core.Packets.C2G;

/// <summary>
/// A click on a merit quest or on a mission of a guild or family
/// </summary>
public class CSTodayAssignmentPacket() : GamePacket(CSOffsets.CSTodayAssignmentPacket, 5)
{
    public uint RealStep { get; private set; }
    public TodayAssignmentRequest Request { get; private set; }

    public override void Read(PacketStream stream)
    {
        RealStep = stream.ReadUInt32();
        Request = (TodayAssignmentRequest)stream.ReadByte();

        Logger.Debug($"TodayAssignment, step {RealStep}, request {Request}");
        Connection?.ActiveChar?.TodayAssignments.Handle(RealStep, Request);
    }
}
