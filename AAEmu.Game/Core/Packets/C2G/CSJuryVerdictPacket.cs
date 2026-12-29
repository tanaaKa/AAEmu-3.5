using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.C2G;

public class CSJuryVerdictPacket() : GamePacket(CSOffsets.CSJuryVerdictPacket, 5)
{
    public override void Read(PacketStream stream)
    {
        var trial = stream.ReadUInt32();
        var jury = stream.ReadInt32();
        var sentence = stream.ReadByte();

        var trialData = TrialManager.Instance.GetTrial(trial);
        if (trialData != null)
            TrialManager.JuryVerdict(Connection.ActiveChar, trialData, jury, sentence);
    }
}
