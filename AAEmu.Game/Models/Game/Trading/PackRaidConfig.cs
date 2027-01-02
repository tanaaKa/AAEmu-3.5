namespace AAEmu.Game.Models.Game.Trading;

/// <summary>
/// Ambushes on players who carry trade packs, see <see cref="Core.Managers.PackRaidManager"/>
/// </summary>
public class PackRaidConfig
{
    /// <summary>Turns the ambushes on or off</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// How likely somebody is ambushed on a trip with trade packs, in percent. Whoever is lucky has peace until the end
    /// of the trip. Whoever is ambushed takes the same chance again once the next ambush is due.
    /// </summary>
    public int Chance { get; set; } = 50;

    /// <summary>The first ambush is due after at least this many meters with a pack</summary>
    public int FirstAfterMin { get; set; } = 250;

    /// <summary>The first ambush is due after at most this many meters with a pack</summary>
    public int FirstAfterMax { get; set; } = 700;

    /// <summary>After a won ambush the next one is due at least this many meters later</summary>
    public int NextAfterMin { get; set; } = 1200;

    /// <summary>After a won ambush the next one is due at most this many meters later</summary>
    public int NextAfterMax { get; set; } = 2500;

    /// <summary>
    /// After beaten raiders nobody ambushes the players for this many minutes, whatever they carry. 0 switches the rest off.
    /// Bots that attack players have their own rest, see <see cref="BotsConfig.PvpPauseMinutes"/>.
    /// </summary>
    public int RestMinutes { get; set; } = 15;

    /// <summary>Whoever only ran away meets the next raiders this many meters later</summary>
    public int NextAfterEscape { get; set; } = 350;

    /// <summary>Raiders for one player with one pack</summary>
    public double Raiders { get; set; } = 2;

    /// <summary>More raiders for every other player who travels along</summary>
    public double RaidersPerPlayer { get; set; } = 2;

    /// <summary>More raiders for every other pack</summary>
    public double RaidersPerPack { get; set; } = 0.5;

    /// <summary>The most raiders of one ambush on land</summary>
    public int MaxRaiders { get; set; } = 14;

    /// <summary>One more ghost ship for this many packs</summary>
    public int PacksPerShip { get; set; } = 6;

    /// <summary>The most ghost ships of one ambush at sea</summary>
    public int MaxShips { get; set; } = 3;

    /// <summary>The level of the raiders compared to the highest level among the players</summary>
    public int LevelOffset { get; set; }

    /// <summary>How much of its health a ghost ship comes with, in percent. It was made for a whole fleet.</summary>
    public int ShipHealth { get; set; } = 20;

    /// <summary>How fast raiders run after a mount or a vehicle at most, in meters per second</summary>
    public float FastestRaider { get; set; } = 13f;

    /// <summary>How long a dropped pack lies next to raiders before they carry it off, in seconds. 0 leaves it to its owner.</summary>
    public int StealSeconds { get; set; } = 45;

    /// <summary>How long raiders stay at most, in minutes</summary>
    public int MaxMinutes { get; set; } = 8;

    /// <summary>Raiders give no experience and no loot, so that nobody carries a pack around to hunt them</summary>
    public bool NoRewards { get; set; } = true;

    /// <summary>Also ambushes bots that carry packs</summary>
    public bool Bots { get; set; }
}
