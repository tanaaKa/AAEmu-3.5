using AAEmu.Game.Models.Game.Quests.Templates;
using AAEmu.Game.Models.Game.Units;

namespace AAEmu.Game.Models.Game.Quests.Acts;

/// <summary>
/// Take part in the war of a zone. All four ranks count and the server does not rank the sides, so being there at the end is enough.
/// </summary>
public class QuestActObjConquestWar(QuestComponentTemplate parentComponent) : QuestActTemplate(parentComponent)
{
    public override bool CountsAsAnObjective => true;
    public override int Count => 1;
    public ushort ZoneGroupId { get; set; }

    public override bool RunAct(Quest quest, QuestAct questAct, int currentObjectiveCount)
    {
        Logger.Debug($"{QuestActTemplateName}({DetailId}).RunAct: Quest: {quest.TemplateId}, Owner {quest.Owner.Name} ({quest.Owner.Id}), ZoneGroupId {ZoneGroupId}");
        return currentObjectiveCount >= Count;
    }

    public override void InitializeAction(Quest quest, QuestAct questAct)
    {
        base.InitializeAction(quest, questAct);
        quest.Owner.Events.OnWarEnded += questAct.OnWarEnded;
    }

    public override void FinalizeAction(Quest quest, QuestAct questAct)
    {
        quest.Owner.Events.OnWarEnded -= questAct.OnWarEnded;
        base.FinalizeAction(quest, questAct);
    }

    public override void OnWarEnded(QuestAct questAct, object sender, OnWarEndedArgs args)
    {
        if (questAct.Id == ActId && args.ZoneGroupId == ZoneGroupId)
            SetObjective(questAct, Count);
    }
}
