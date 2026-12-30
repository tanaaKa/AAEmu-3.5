namespace AAEmu.Game.Models.Game.Features;

/// <summary>
/// Switches for features of the client that the emulator did not have. Each one can be turned off on its own.
/// </summary>
public class ExtraFeaturesConfig
{
    /// <summary>Otherworld, Guarded and other special storage chests that only their owner can open</summary>
    public bool PrivateChests { get; set; } = true;

    /// <summary>The button that returns a letter to its sender</summary>
    public bool ReturnMail { get; set; } = true;

    /// <summary>Asks the raid leader to hand over the raid when somebody with more leadership joins</summary>
    public bool RaidLeaderOffers { get; set; } = true;

    /// <summary>Refining items with a refining tool</summary>
    public bool ItemSmelting { get; set; } = true;

    /// <summary>Crates that are opened with a key</summary>
    public bool KeyCrates { get; set; } = true;

    /// <summary>The Gender Swap Certificate</summary>
    public bool GenderChange { get; set; } = true;

    /// <summary>Community centers, bridges and other objects that players build up with donations</summary>
    public bool Donations { get; set; } = true;

    /// <summary>Residents of a zone, their contribution points and their share of the fees</summary>
    public bool CommunityCenters { get; set; } = true;

    /// <summary>How much of the money spent on shops and crafting in a zone goes to its residents, in percent</summary>
    public double CommunityCenterFeePercent { get; set; } = 10;

    /// <summary>Rebuilding a house into another design</summary>
    public bool HouseRemodeling { get; set; } = true;

    /// <summary>Turning a house with a Housing Rotation Certificate</summary>
    public bool HouseRotation { get; set; } = true;

    /// <summary>The certificate that lets a house hold more furniture</summary>
    public bool HouseDecorLimit { get; set; } = true;

    /// <summary>The board where guilds look for members and players apply</summary>
    public bool GuildRecruitment { get; set; } = true;

    /// <summary>Calling guild members with a Guild Flare</summary>
    public bool GuildSummon { get; set; } = true;

    /// <summary>Guild wars, which the client calls Dominion</summary>
    public bool GuildWars { get; set; } = true;

    /// <summary>Daily missions of guilds</summary>
    public bool GuildMissions { get; set; } = true;

    /// <summary>Daily missions of families</summary>
    public bool FamilyMissions { get; set; } = true;

    /// <summary>
    /// Sends the name, level, texts and size of a family to its members.
    /// Turn this off when the client log shows an error for packet 223, 319 or 728.
    /// </summary>
    public bool FamilyDetails { get; set; } = true;

    /// <summary>Joining, leaving and expelling costs a Family Certificate</summary>
    public bool FamilyCertificates { get; set; } = true;

    /// <summary>How long somebody who left a guild has to wait for the next one, 0 for no wait</summary>
    public double GuildRejoinHours { get; set; } = 24;

    /// <summary>How long somebody who left a family has to wait for the next one, 0 for no wait</summary>
    public double FamilyRejoinHours { get; set; } = 24;

    /// <summary>Experience that a family gets once a day for each member who logs in</summary>
    public int FamilyLoginExp { get; set; } = 10;
}
