using AAEmu.Game.Models.Game.Quests.Templates;

namespace AAEmu.Game.Models.Game.Quests.Acts;

/// <summary>
/// Gives an item whose number depends on the rank in a battle. The server keeps no such ranking, so everyone gets the reward of the lowest rank.
/// </summary>
public class QuestActSupplyRankedItem(QuestComponentTemplate parentComponent) : QuestActSupplyItem(parentComponent)
{
    private const int LowestRank = 4;

    public int Rank { get; set; }

    public override bool RunAct(Quest quest, QuestAct questAct, int currentObjectiveCount) =>
        Rank != LowestRank || base.RunAct(quest, questAct, currentObjectiveCount);
}
