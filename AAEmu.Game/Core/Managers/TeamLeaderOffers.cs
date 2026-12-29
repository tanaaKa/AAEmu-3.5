using System.Collections.Concurrent;

using AAEmu.Commons.Network;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Team;

using NLog;

namespace AAEmu.Game.Core.Managers;

/// <summary>
/// Offers the lead of a raid to somebody with more leadership who joins it.
/// The leader is asked first, then the new member, and either of them can refuse.
/// </summary>
public class TeamLeaderOffers(TeamManager teamManager)
{
    private sealed record Offer(uint OwnerId, uint CandidateId, TeamLeaderOfferDetails Details, DateTime Time, bool OwnerAgreed);

    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

    /// <summary>How long a question waits for its answer</summary>
    internal static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(60);

    private readonly ConcurrentDictionary<uint, Offer> _offers = new(); // teamId, Offer

    /// <summary>
    /// Leadership decides and the level only counts between equals.
    /// Gear is left out because it would raise the question with almost everybody who joins.
    /// </summary>
    internal static TeamLeaderOfferReason Compare(Character owner, Character candidate)
    {
        if (candidate.LeadershipPoint != owner.LeadershipPoint)
            return candidate.LeadershipPoint > owner.LeadershipPoint ? TeamLeaderOfferReason.LeadershipPoint : TeamLeaderOfferReason.None;

        return candidate.Level > owner.Level ? TeamLeaderOfferReason.Level : TeamLeaderOfferReason.None;
    }

    /// <summary>
    /// Asks the raid leader when the new member would be the better one. Bots neither lead nor are they asked.
    /// </summary>
    public void OnJoined(Team team, Character candidate, DateTime now)
    {
        if (!AppConfiguration.Instance.ExtraFeatures.RaidLeaderOffers || team.IsParty || BotManager.IsBot(candidate))
            return;

        var owner = GetMember(team, team.OwnerId);
        if (owner is not { IsOnline: true } || BotManager.IsBot(owner) || owner.Id == candidate.Id)
            return;

        // One question at a time, the client shows a single window for it
        if (_offers.TryGetValue(team.Id, out var open) && open.OwnerId == owner.Id && now - open.Time < Lifetime)
            return;

        var reason = Compare(owner, candidate);
        if (reason == TeamLeaderOfferReason.None)
            return;

        var gearScore = (uint)Math.Max(0, GearScoreCalculator.Calculate(candidate));
        var details = new TeamLeaderOfferDetails(reason, 0, candidate.LeadershipPoint, candidate.Level, gearScore);
        _offers[team.Id] = new Offer(owner.Id, candidate.Id, details, now, false);
        Logger.Info($"[LEAD] {owner.Name} is asked to hand raid {team.Id} over to {candidate.Name}, reason {reason}");
        owner.SendPacket(new SCTeamAskHandOverOwnerPacket(team.Id, candidate.Id, details));
    }

    /// <param name="answersAsOwner">Whether it is the answer of the raid leader</param>
    public void Answer(Character character, uint teamId, uint candidateId, bool accept, bool answersAsOwner) =>
        Answer(character, teamId, candidateId, accept, answersAsOwner, DateTime.UtcNow);

    internal void Answer(Character character, uint teamId, uint candidateId, bool accept, bool answersAsOwner, DateTime now)
    {
        if (character == null || !_offers.TryGetValue(teamId, out var offer) || offer.CandidateId != candidateId)
            return;

        // Only the one whose turn it is can answer
        if (offer.OwnerAgreed == answersAsOwner || character.Id != (answersAsOwner ? offer.OwnerId : offer.CandidateId))
            return;

        if (!_offers.TryRemove(new KeyValuePair<uint, Offer>(teamId, offer)))
            return;

        Logger.Info($"[LEAD] {character.Name} answered the offer for raid {teamId}, accept {accept}");
        var team = teamManager.GetActiveTeam(teamId);
        var owner = team == null ? null : GetMember(team, offer.OwnerId);
        var candidate = team == null ? null : GetMember(team, offer.CandidateId);
        if (now - offer.Time >= Lifetime || owner == null || team.OwnerId != offer.OwnerId || candidate is not { IsOnline: true })
            return;

        if (answersAsOwner)
        {
            if (!accept)
                return;

            _offers[teamId] = offer with { OwnerAgreed = true, Time = now };
            candidate.SendPacket(new SCTeamAskAcceptOwnerOfferPacket(teamId, candidateId, offer.Details));
            return;
        }

        var result = new SCTeamHandOverOwnerOfferResultPacket(teamId, candidateId, accept);
        owner.SendPacket(result);
        candidate.SendPacket(result);
        if (accept)
            teamManager.MakeTeamOwner(owner, teamId, candidateId);
    }

    /// <summary>
    /// Reads the answer of the client. Character ids have 4 bytes in the other team packets of 3.5 and 8 bytes in later clients, the length tells which it is.
    /// </summary>
    internal static (uint TeamId, uint CandidateId, bool Accept) ReadAnswer(PacketStream stream)
    {
        var longIds = stream.LeftBytes >= sizeof(uint) + 2 * sizeof(ulong) + 2;
        var teamId = stream.ReadUInt32();
        _ = longIds ? stream.ReadUInt64() : stream.ReadUInt32();
        var candidateId = longIds ? (uint)stream.ReadUInt64() : stream.ReadUInt32();
        _ = stream.ReadSByte();
        return (teamId, candidateId, stream.ReadBoolean());
    }

    private static Character GetMember(Team team, uint id) => team.Members.FirstOrDefault(member => member?.Character?.Id == id)?.Character;
}
