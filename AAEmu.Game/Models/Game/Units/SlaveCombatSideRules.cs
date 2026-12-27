#nullable enable

using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.DoodadObj.Static;
using AAEmu.Game.Models.StaticValues;

namespace AAEmu.Game.Models.Game.Units;

/// <summary>
/// Бесхозный slave дружественной фракции (мировые пушки) дерется как водитель.
/// </summary>
public static class SlaveCombatSideRules
{
    /// <returns>Водитель, от имени которого считается урон, или null, чтобы оставить фракцию юнита.</returns>
    public static Character? DriverSide(
        bool hasSummoner,
        uint ownerObjId,
        uint ownFactionId,
        IReadOnlyDictionary<AttachPointKind, Character>? attachedCharacters)
    {
        // The cannons of the dwarves in Aubre Cradle belong to Andelph
        if (hasSummoner || ownerObjId != 0 || attachedCharacters == null ||
            ownFactionId is not ((uint)FactionsEnum.Friendly or (uint)FactionsEnum.Andelph))
            return null;

        return attachedCharacters.TryGetValue(AttachPointKind.Driver, out var driver) ? driver : null;
    }
}
