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
}
