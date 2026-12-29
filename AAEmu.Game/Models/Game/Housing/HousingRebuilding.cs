namespace AAEmu.Game.Models.Game.Housing;

/// <summary>
/// A design that a house can be remodeled into
/// </summary>
/// <param name="HousingId">The new building</param>
/// <param name="SkillId">The skill that starts the work</param>
/// <param name="Materials">What the work uses up</param>
public sealed record HousingRebuilding(uint HousingId, uint SkillId, List<(uint ItemId, int Count)> Materials);
