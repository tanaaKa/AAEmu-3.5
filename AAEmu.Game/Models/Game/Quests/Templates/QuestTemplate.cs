using AAEmu.Game.Models.Game.Quests.Static;

namespace AAEmu.Game.Models.Game.Quests.Templates;

public class QuestTemplate : IQuestTemplate
{
    public uint Id { get; set; }
    public string Name { get; set; }
    public bool Repeatable { get; set; }
    public byte Level { get; set; }
    public byte MinLevel { get; set; }
    public byte MaxLevel { get; set; }
    public bool Selective { get; set; }
    public bool Successive { get; set; }
    public bool RestartOnFail { get; set; }
    public uint ChapterIdx { get; set; }
    public uint QuestIdx { get; set; }
    public int Priority { get; set; }
    public byte Race { get; set; }
    public uint MilestoneId { get; set; } // TODO: no DB column, stale
    public bool LetItDone { get; set; }
    public QuestDetail DetailId { get; set; }
    public uint ZoneId { get; set; }
    public uint CategoryId { get; set; }
    public int Degree { get; set; }
    public bool UseQuestCamera { get; set; }
    public int Score { get; set; }
    /// <summary>
    /// Each objective gives points and any mix that reaches the score is enough. In the 3.5 data all quests with a score work like this, with or without LetItDone.
    /// </summary>
    public bool CountsPoints => Score > 0;
    public bool UseAcceptMessage { get; set; }
    public bool UseCompleteMessage { get; set; }
    public uint GradeId { get; set; }

    /// <summary>
    /// Whether a character of this level may start the quest. The client uses the same limits.
    /// Quests that are switched off have a minimum level nobody can reach.
    /// </summary>
    public bool IsForLevel(int level) => level >= MinLevel && (MaxLevel == 0 || level <= MaxLevel);

    public IDictionary<uint, QuestComponentTemplate> Components { get; set; } = new Dictionary<uint, QuestComponentTemplate>();

    public QuestComponentTemplate GetFirstComponent(QuestComponentKind step)
    {
        return Components.Values
                .FirstOrDefault(cp => cp.KindId == step);
    }
    public QuestComponentTemplate[] GetComponents(QuestComponentKind step)
    {
        return Components.Values
                .Where(cp => cp.KindId == step)
                .ToArray();
    }
    public QuestComponentTemplate[] GetComponents(uint componentId)
    {
        return Components.Values
                .Where(cp => cp.Id == componentId)
                .ToArray();
    }
}
