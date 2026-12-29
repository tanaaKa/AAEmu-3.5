using AAEmu.Game.Models.Game.Char;

namespace AAEmu.Game.Core.Managers;

public interface IPackRaidManager : IInitializable
{
    /// <summary>
    /// Has raiders come for somebody at once
    /// </summary>
    /// <returns>What happened, for the one who asked</returns>
    string RaidNow(Character character);

    /// <summary>Sends all raiders away</summary>
    /// <returns>How many ambushes were ended</returns>
    int Clear();

    /// <summary>A few lines on what is going on</summary>
    List<string> Describe();
}
