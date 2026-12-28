using System.Collections.Concurrent;
using System.Numerics;
using AAEmu.Game.Models.Game.NPChar;

namespace AAEmu.Game.Models.Game.Indun;

/// <summary>
/// Remembers the bosses a group has killed, they stay dead for as long as the dungeon exists
/// </summary>
public class DungeonKills
{
    private readonly ConcurrentDictionary<(uint, int, int, int), byte> _dead = new();

    /// <summary>
    /// Tells if a monster of a group's dungeon comes back after its death
    /// </summary>
    /// <param name="grade">Grade of the monster</param>
    /// <param name="savedByGame">The game data saves the state of its spawner with the dungeon</param>
    /// <param name="marked">The spawn file says that it stays dead</param>
    public static bool StaysDead(NpcGradeType grade, bool savedByGame, bool marked)
    {
        return marked || savedByGame ||
               grade is NpcGradeType.BossA or NpcGradeType.BossB or NpcGradeType.BossC or NpcGradeType.BossS;
    }

    public void Remember(uint npcId, Vector3 place) => _dead.TryAdd(Key(npcId, place), 0);

    public bool Contains(uint npcId, Vector3 place) => _dead.ContainsKey(Key(npcId, place));

    /// <summary>
    /// Several spawners can share one place, so the place counts and not the spawner
    /// </summary>
    private static (uint, int, int, int) Key(uint npcId, Vector3 place)
    {
        return (npcId, (int)MathF.Round(place.X), (int)MathF.Round(place.Y), (int)MathF.Round(place.Z));
    }
}
