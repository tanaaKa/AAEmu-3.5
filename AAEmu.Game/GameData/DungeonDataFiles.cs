using AAEmu.Commons.IO;
using AAEmu.Commons.Utils;

using NLog;

namespace AAEmu.Game.GameData;

/// <summary>
/// A monster of a Greater dungeon that fights with the skills of its namesake in the ordinary dungeon
/// </summary>
public class GreaterDungeonMonster
{
    public uint NpcId { get; set; }
    public uint UsesSkillsOf { get; set; }
    public string Name { get; set; }
}

/// <summary>
/// What the death of a boss opens in a dungeon that has no scripts in the game data
/// </summary>
public class DungeonBossScript
{
    public string Name { get; set; }
    public uint ZoneGroupId { get; set; }
    public uint NpcId { get; set; }
    public List<DungeonBossScriptPhase> Opens { get; set; } = [];
}

public class DungeonBossScriptPhase
{
    public uint DoodadId { get; set; }
    public uint Phase { get; set; }
}

/// <summary>
/// Loot a dungeon can not be finished without and that no monster has in the game data
/// </summary>
public class DungeonMonsterLoot
{
    public string Name { get; set; }
    public uint NpcId { get; set; }
    public uint LootPackId { get; set; }
}

/// <summary>
/// Additions to the dungeon data of the game that this server keeps in its own files
/// </summary>
public static class DungeonDataFiles
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

    public static List<GreaterDungeonMonster> LoadGreaterMonsters() => Load<GreaterDungeonMonster>("GreaterDungeonMonsters.json");

    public static List<DungeonBossScript> LoadBossScripts() => Load<DungeonBossScript>("DungeonBossScripts.json");

    public static List<DungeonMonsterLoot> LoadMonsterLoot() => Load<DungeonMonsterLoot>("DungeonMonsterLoot.json");

    private static List<T> Load<T>(string name)
    {
        var path = Path.Combine(FileManager.AppPath, "Data", name);
        if (!File.Exists(path))
        {
            Logger.Info($"{name} not found, nothing added to the dungeons from it");
            return [];
        }

        if (JsonHelper.TryDeserializeObject(File.ReadAllText(path), out List<T> entries, out var error))
            return entries ?? [];

        Logger.Error(error, $"{name} can not be read");
        return [];
    }
}
