using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Models.Game.Crime;

namespace AAEmu.Game.Core.Packets.C2G;

public class CSCancelTrialPacket() : GamePacket(CSOffsets.CSCancelTrialPacket, 5)
{
    public override void Read(PacketStream stream)
    {
        var trial = stream.ReadUInt32();

        var trialData = TrialManager.Instance.GetTrial(trial);
        if (trialData?.Defendant != null && trialData.Defendant == Connection.ActiveChar && trialData.Step < TrialStep.TrialCancelled)
            TrialManager.Instance.ResultIsGuilty(Connection.ActiveChar, trialData, true);
    }
}
