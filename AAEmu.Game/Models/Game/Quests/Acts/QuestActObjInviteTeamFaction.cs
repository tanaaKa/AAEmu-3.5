using AAEmu.Game.Models.Game.Quests.Templates;

namespace AAEmu.Game.Models.Game.Quests.Acts;

/// <summary>
/// Asks for new guild members with a certain buff. Nothing gives this buff on the server so far, the quest just must not finish by itself.
/// </summary>
public class QuestActObjInviteTeamFaction(QuestComponentTemplate parentComponent) : QuestActTemplate(parentComponent)
{
    public override bool CountsAsAnObjective => true;
    public uint BuffId { get; set; }

    public override bool RunAct(Quest quest, QuestAct questAct, int currentObjectiveCount)
    {
        Logger.Debug($"{QuestActTemplateName}({DetailId}).RunAct: Quest: {quest.TemplateId}, Owner {quest.Owner.Name} ({quest.Owner.Id}), BuffId {BuffId}, Count {currentObjectiveCount}/{Count}");
        return currentObjectiveCount >= Count;
    }
}
