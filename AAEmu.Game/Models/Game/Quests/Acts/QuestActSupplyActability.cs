using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Quests.Templates;

namespace AAEmu.Game.Models.Game.Quests.Acts;

/// <summary>
/// Gives proficiency points as a reward
/// </summary>
public class QuestActSupplyActability(QuestComponentTemplate parentComponent) : QuestActTemplate(parentComponent)
{
    public uint ActabilityId { get; set; }
    public int Point { get; set; }

    public override bool RunAct(Quest quest, QuestAct questAct, int currentObjectiveCount)
    {
        Logger.Debug($"{QuestActTemplateName}({DetailId}).RunAct: Quest: {quest.TemplateId}, Owner {quest.Owner.Name} ({quest.Owner.Id}), ActabilityId {ActabilityId}, Point {Point}");
        if (quest.Owner is Character player && player.Actability.AddPoint(ActabilityId, Point) != 0)
            player.Actability.Send();
        return true;
    }
}
