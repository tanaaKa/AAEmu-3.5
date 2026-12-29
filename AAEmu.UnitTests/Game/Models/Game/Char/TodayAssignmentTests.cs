using AAEmu.Commons.Network;
using AAEmu.Game.Core.Packets.C2G;
using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game.Char;

namespace AAEmu.UnitTests.Game.Models.Game.Char;

public class TodayAssignmentTests
{
    // The rows of the game data. The one for beginners has no reward.
    private static readonly TodayQuestReward[] s_rewards =
    [
        new(17, 2, 36007, 1), new(29, 2, 36007, 1), new(29, 4, 39082, 1), new(49, 2, 36007, 1), new(49, 3, 39082, 1), new(49, 5, 39083, 1),
        new(50, 3, 36007, 1), new(50, 4, 39083, 1), new(50, 6, 39085, 1), new(55, 3, 36007, 1), new(55, 5, 39085, 1), new(55, 7, 39085, 1), new(9, 0, 0, 0)
    ];

    [Test]
    [Arguments(55, 3, 36007u)]
    [Arguments(55, 4, 0u)]
    [Arguments(55, 5, 39085u)]
    [Arguments(50, 4, 39083u)]
    [Arguments(30, 3, 39082u)]
    [Arguments(10, 2, 36007u)]
    [Arguments(9, 2, 0u)]
    [Arguments(60, 3, 0u)]
    public async Task RewardsFor_LevelAndNumberOfQuests_FindsTheRewardOfThatNumber(int level, int completed, uint expected)
    {
        var rewards = TodayAssignmentRules.RewardsFor(s_rewards, level, completed).ToList();

        await Assert.That(rewards.Count).IsEqualTo(expected == 0 ? 0 : 1);
        if (expected != 0)
            await Assert.That(rewards[0].ItemId).IsEqualTo(expected);
    }

    [Test]
    public async Task Pick_OnlyOneGroupFits_TakesAFreeQuestOfThatGroup()
    {
        var step = new TodayQuestStep(1, 1, 0, 0, false, [new TodayQuestGroup(1, false, [10, 11]), new TodayQuestGroup(2, false, [20, 21, 22])]);

        var picked = TodayAssignmentRules.Pick(step, group => group.Id == 2, quest => quest != 20, count => count - 1);

        await Assert.That(picked).IsEqualTo((2u, 22u));
    }

    [Test]
    public async Task Pick_NoQuestIsFree_ReturnsNull()
    {
        var step = new TodayQuestStep(1, 1, 0, 0, false, [new TodayQuestGroup(1, false, [10, 11])]);

        await Assert.That(TodayAssignmentRules.Pick(step, _ => true, _ => false, _ => 0)).IsNull();
    }

    [Test]
    public async Task Read_AcceptRequest_ReadsStepAndRequest()
    {
        var packet = new CSTodayAssignmentPacket();

        packet.Read(new PacketStream([0x0C, 0, 0, 0, 2]));

        await Assert.That(packet.RealStep).IsEqualTo(12u);
        await Assert.That(packet.Request).IsEqualTo(TodayAssignmentRequest.Accept);
    }
}
