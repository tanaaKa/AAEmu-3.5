using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Connections;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game.Bots;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Quests;
using AAEmu.Game.Models.Game.Quests.Static;
using AAEmu.Game.Models.Game.Quests.Templates;
using AAEmu.UnitTests.Utils;
using AAEmu.UnitTests.Utils.Mocks;

namespace AAEmu.UnitTests.Game.Models.Game.Char;

/// <summary>
/// What the client is told about the merit quests
/// </summary>
[NotInParallel]
public sealed class TodayAssignmentStateTests
{
    private const uint FreeStep = 1;
    private const uint PaidStep = 2;
    private const uint FreeQuest = 10;

    private readonly SingletonScope _scope = new();
    private readonly List<GamePacket> _packets = [];
    private CharacterMock _player;

    [Before(Test)]
    public void Setup()
    {
        _player = new CharacterMock { Id = 1, Name = "Anarchy", AccountId = 1 };
        _player.Connection = new GameConnection(new BotSession { SkipEncoding = true, PacketObserver = _packets.Add }) { ActiveChar = _player };
        _player.Quests = new CharacterQuests(_player);

        _scope.Install(new UnitRequirementsGameData());
        _scope.Install(new TodayQuestGameData()).Steps =
        [
            new TodayQuestStep(FreeStep, 101, 0, 0, false, [new TodayQuestGroup(5, false, [FreeQuest])]),
            new TodayQuestStep(PaidStep, 102, 8329, 1, false, [new TodayQuestGroup(6, false, [20])])
        ];
        var quest = new QuestTemplate { Id = FreeQuest };
        quest.Components.Add(1, new QuestComponentTemplate(quest) { Id = 1, KindId = QuestComponentKind.Progress });
        SingletonScope.SetField(_scope.Install(new QuestManager(null, null)), "_questTemplates", new Dictionary<uint, QuestTemplate> { [FreeQuest] = quest });
    }

    [After(Test)]
    public void Cleanup() => _scope.Dispose();

    private static string State(uint step, uint group, byte state, byte initial) =>
        Convert.ToHexString(new SCTodayAssignmentChangedPacket(step, group, 0, state, initial).Write(new PacketStream()).GetBytes());

    private List<string> Sent() => _packets.OfType<SCTodayAssignmentChangedPacket>()
        .Select(packet => Convert.ToHexString(packet.Write(new PacketStream()).GetBytes())).ToList();

    [Test]
    public async Task SendOnLogin_SendsLockedQuestsTooBecauseTheClientKeepsThoseOfTheLastCharacter()
    {
        _player.TodayAssignments.UnlockFree(sendPackets: false);

        _player.TodayAssignments.SendOnLogin();

        await Assert.That(Sent()).IsEquivalentTo([State(FreeStep, 5, 1, 1), State(PaidStep, 0, 0, 1)]);
    }

    [Test]
    public async Task Handle_UnlockOfAnOpenQuest_TellsTheClientItsState()
    {
        _player.TodayAssignments.UnlockFree(sendPackets: false);

        _player.TodayAssignments.Handle(101, TodayAssignmentRequest.Unlock);

        await Assert.That(Sent()).IsEquivalentTo([State(FreeStep, 5, 1, 0)]);
        await Assert.That(_player.TodayAssignments.GetState(FreeStep)).IsEqualTo(TodayAssignmentState.Ready);
    }
}
