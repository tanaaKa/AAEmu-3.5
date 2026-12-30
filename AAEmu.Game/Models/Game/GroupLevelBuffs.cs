using AAEmu.Game.Core.Managers;
using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game.Char;

namespace AAEmu.Game.Models.Game;

/// <summary>
/// Buffs that a character has from the level of the own guild and family
/// </summary>
public static class GroupLevelBuffs
{
    /// <summary>
    /// Has to be called whenever a character enters the world and whenever the guild, the family or one of their levels changes
    /// </summary>
    public static void Refresh(Character character)
    {
        if (character?.Buffs == null)
            return;

        var data = GroupLevelGameData.Instance;
        var guildLevel = character.Expedition is { isDisbanded: false } guild ? data.GetExpeditionLevel(guild.Progress.Level) : null;
        Apply(character, data.ExpeditionLevels.Select(row => row.BuffId), guildLevel?.BuffId ?? 0);

        var family = FamilyManager.TryGetInstance(out var families) ? families.GetFamilyOf(character) : null;
        Apply(character, data.FamilyLevels.Select(row => row.BuffId), family == null ? 0 : data.FamilyLevels.LastOrDefault(row => row.Level <= family.Level).BuffId);

        // The daily missions depend on the same things
        character.TodayAssignments?.RefreshGroupMissions();
    }

    private static void Apply(Character character, IEnumerable<uint> all, uint wanted)
    {
        foreach (var buffId in all)
            if (buffId != 0 && buffId != wanted && character.Buffs.CheckBuff(buffId))
                character.Buffs.RemoveBuff(buffId);
        if (wanted != 0 && !character.Buffs.CheckBuff(wanted))
            character.Buffs.AddBuff(wanted, character);
    }
}
