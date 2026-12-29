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
}
