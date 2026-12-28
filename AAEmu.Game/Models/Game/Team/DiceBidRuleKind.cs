namespace AAEmu.Game.Models.Game.Team;

/// <summary>
/// The bid type of a group member for loot rolls
/// </summary>
public enum DiceBidRuleKind : sbyte
{
    Default = 1,
    AutoAccept = 2,
    AutoGiveUp = 3
}
