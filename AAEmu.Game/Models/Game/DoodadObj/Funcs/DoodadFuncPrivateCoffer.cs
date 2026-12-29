namespace AAEmu.Game.Models.Game.DoodadObj.Funcs;

/// <summary>
/// A chest that only its owner can open. Some of them only take certain kinds of items.
/// </summary>
public class DoodadFuncPrivateCoffer : DoodadFuncCoffer
{
    /// <summary>The item categories the chest takes, empty when it takes everything</summary>
    public HashSet<int> AllowedItemCategoryIds { get; } = [];
}
