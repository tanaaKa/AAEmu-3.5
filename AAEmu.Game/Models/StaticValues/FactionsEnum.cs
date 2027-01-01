namespace AAEmu.Game.Models.StaticValues;

public enum FactionsEnum : uint
{
    Invalid = 0,
    Friendly = 1,
    Neutral = 2,
    Hostile = 3,

    /// <summary>Protects the zones the client calls "Peace Zone", where nobody may fight players</summary>
    PeaceZone = 5,

    Nuian = 101,
    Elf = 103,
    Andelph = 104,
    Harani = 109,
    Firran = 113,

    Monstrosity = 115,
    Animal = 116,
    NuiaAlliance = 148,
    HaranyaAlliance = 149,

    RedTeam = 159,
    BlueTeam = 160,

    Pirate = 161,
    PcFriendly = 165,
    Fish = 172,
}
