using System.Reflection;
using System.Runtime.CompilerServices;

using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.InstantGame;
using AAEmu.Game.Models.Game.InstantGame.Static;

using RuntimeInstantGame = AAEmu.Game.Models.Game.InstantGame.InstantGame;

namespace AAEmu.UnitTests.Game.Models.Game.InstantGame;

/// <summary>
/// The result window shows the rating after the match and its change as "Points"
/// </summary>
public class ArenaRatingResultTests
{
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task ApplyArenaRating_DecidedMatches_MoveBothRatings(bool firstWins)
    {
        var first = new Character(null) { Id = 1 };
        var second = new Character(null) { Id = 2 };

        var (firstMember, secondMember) = Play(first, second, firstWins ? VictoryState.Win : VictoryState.Lose,
            firstWins ? VictoryState.Lose : VictoryState.Win, BattlefieldEndingReason.AchievementRoundWinCount);

        var sign = firstWins ? 1 : -1;
        await Assert.That((firstMember.Score, firstMember.Bonus)).IsEqualTo((4000 + 50 * sign, 50 * sign));
        await Assert.That((secondMember.Score, secondMember.Bonus)).IsEqualTo((4000 - 50 * sign, -50 * sign));

        // The next match goes on from there, the winner is the favourite now
        (firstMember, secondMember) = Play(first, second, firstMember.Corps.State, secondMember.Corps.State,
            BattlefieldEndingReason.TimeoverCompareRoundWinCount);
        await Assert.That(Math.Abs(firstMember.Bonus)).IsEqualTo(49);
        await Assert.That(firstMember.Score).IsEqualTo(4000 + 99 * sign);
        await Assert.That(secondMember.Score).IsEqualTo(4000 - 99 * sign);
        await Assert.That(first.GetArenaRating(7)).IsEqualTo(4000);
    }

    [Test]
    [Arguments(VictoryState.Draw, VictoryState.Draw, BattlefieldEndingReason.TimeoverDraw)]
    [Arguments(VictoryState.Win, VictoryState.Lose, BattlefieldEndingReason.UnearnedWin)]
    public async Task ApplyArenaRating_UndecidedMatches_ShowTheRatingUnchanged(VictoryState firstState, VictoryState secondState,
        BattlefieldEndingReason reason)
    {
        var (firstMember, secondMember) = Play(new Character(null) { Id = 1 }, new Character(null) { Id = 2 }, firstState, secondState, reason);

        await Assert.That((firstMember.Score, firstMember.Bonus)).IsEqualTo((4000, 0));
        await Assert.That((secondMember.Score, secondMember.Bonus)).IsEqualTo((4000, 0));
    }

    private static (InstantGameTeamMember First, InstantGameTeamMember Second) Play(Character first, Character second,
        VictoryState firstState, VictoryState secondState, BattlefieldEndingReason reason)
    {
        var firstTeam = new InstantGameTeamResult(firstState, 159);
        var secondTeam = new InstantGameTeamResult(secondState, 160);
        var firstMember = new InstantGameTeamMember { Character = first, Corps = firstTeam };
        var secondMember = new InstantGameTeamMember { Character = second, Corps = secondTeam };
        firstTeam.Members.Add(firstMember);
        secondTeam.Members.Add(secondMember);

        var game = (RuntimeInstantGame)RuntimeHelpers.GetUninitializedObject(typeof(RuntimeInstantGame));
        SetField(game, "_battlefield", new Battlefield
        {
            Id = 13,
            RuleSet = new GameRuleSet { Mode = 1, CorpsSize = 1, RoundWinAllKillCorps = true, PlayRoundCount = 3, VictoryRoundWinCount = 2 }
        });
        SetField(game, "_corps1Result", firstTeam);
        SetField(game, "_corps2Result", secondTeam);
        SetField(game, "_members", new Dictionary<Character, InstantGameTeamMember> { [first] = firstMember, [second] = secondMember });
        typeof(RuntimeInstantGame).GetMethod("ApplyArenaRating", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(game, [reason]);
        return (firstMember, secondMember);
    }

    private static void SetField(RuntimeInstantGame game, string name, object value) =>
        typeof(RuntimeInstantGame).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, value);
}
