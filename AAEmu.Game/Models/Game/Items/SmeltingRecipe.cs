namespace AAEmu.Game.Models.Game.Items;

public sealed record SmeltingCost(uint ItemId, int Count);

public sealed record SmeltingResult(uint ItemId, byte Grade, int Weight);

/// <summary>
/// One way to refine an item. The results are sorted from a failure to a great success.
/// </summary>
public sealed record SmeltingRecipe(uint ItemId, uint SkillId, int Amount, int Money, int Proficiency,
    IReadOnlyList<SmeltingCost> Costs, IReadOnlyList<SmeltingResult> Results)
{
    /// <summary>
    /// Picks a result by its weight
    /// </summary>
    /// <returns>The position in the list, which is also the number the client knows it by, or -1 without any results</returns>
    public int Roll(Random random)
    {
        var roll = random.Next(Math.Max(1, Results.Sum(result => result.Weight)));
        for (var i = 0; i < Results.Count; i++)
        {
            roll -= Results[i].Weight;
            if (roll < 0)
                return i;
        }

        return Results.Count - 1;
    }
}
