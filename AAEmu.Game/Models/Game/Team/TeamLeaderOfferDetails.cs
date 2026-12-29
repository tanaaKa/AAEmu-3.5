using AAEmu.Commons.Network;

namespace AAEmu.Game.Models.Game.Team;

/// <summary>Why somebody would be the better raid leader, the client puts it into the question</summary>
public enum TeamLeaderOfferReason : sbyte
{
    HigherHeroGrade = 0,
    HigherHero = 1,
    LeadershipPeriodPoint = 2,
    LeadershipPoint = 3,
    Level = 4,
    GearScore = 5,
    None = 6
}

/// <summary>
/// What the client shows about the member who could lead the raid
/// </summary>
public readonly record struct TeamLeaderOfferDetails(TeamLeaderOfferReason Reason, int LeadershipPeriodPoint, int LeadershipPoint, byte Level, uint GearScore)
{
    public void Write(PacketStream stream)
    {
        stream.Write((sbyte)Reason);
        stream.Write(LeadershipPeriodPoint);
        stream.Write(LeadershipPoint);
        stream.Write(Level);
        stream.Write(GearScore);
    }
}
