using System.Reflection;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Network.Connections;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.Bots;
using AAEmu.Game.Models.Game.Quests;
using AAEmu.Game.Models.Game.Quests.Acts;
using AAEmu.Game.Models.Game.Quests.Static;
using AAEmu.Game.Models.Game.Quests.Templates;
using AAEmu.UnitTests.Utils;
using AAEmu.UnitTests.Utils.Mocks;

namespace AAEmu.UnitTests.Game.Models.Game.Quests;

[NotInParallel]
public class QuestStepTests
{
    private static readonly FieldInfo s_componentId = typeof(SCQuestContextUpdatedPacket).GetField("_componentId", BindingFlags.NonPublic | BindingFlags.Instance)!;
    private readonly SingletonScope _managers = new();
    private readonly Dictionary<uint, QuestComponentTemplate> _components = [];

    [Before(Test)]
    public void Setup()
    {
        var quests = _managers.Install(new QuestManager(Mock.Of<ITaskManager>().Object, Mock.Of<IZoneManager>().Object));
        SingletonScope.SetField(quests, "_componentTemplates", _components);
    }

    [After(Test)]
    public void Teardown() => _managers.Dispose();

    [Test]
    [Arguments(1, false, true)]
    [Arguments(0, false, false)]
    // With somebody to report to the player decides when it is done
    [Arguments(1, true, false)]
    public async Task RunComponents_QuestThatCompletesItself_MovesOnWithoutAReport(int done, bool hasReadyStep, bool movesOn)
    {
        var template = new QuestTemplate { Id = 3419, LetItDone = true };
        var progress = AddComponent(template, 1, QuestComponentKind.Progress);
        progress.ActTemplates.Add(new QuestActObjInteraction(progress) { ActId = 1, Count = 1, ThisComponentObjectiveIndex = 0 });
        if (hasReadyStep)
            AddComponent(template, 2, QuestComponentKind.Ready);
        var reward = AddComponent(template, 3, QuestComponentKind.Reward);
        reward.ActTemplates.Add(new QuestActConAutoComplete(reward) { ActId = 2 });
        var quest = new Quest(template, new CharacterMock { Id = 1, Name = "Ash" }, Mock.Of<IQuestManager>().Object, Mock.Of<ITaskManager>().Object,
            Mock.Of<ISkillManager>().Object, Mock.Of<IExpressTextManager>().Object, Mock.Of<IWorldManager>().Object);
        quest.Objectives[0] = done;

        var result = quest.QuestSteps[QuestComponentKind.Progress].RunComponents();

        await Assert.That(result).IsEqualTo(movesOn);
    }

    [Test]
    // Harassing the Hunters (5786) at 146 of 100 points with the third objective barely started
    [Arguments(10, 6, 1, QuestObjectiveStatus.QuestComplete, true)]
    [Arguments(10, 0, 0, QuestObjectiveStatus.QuestComplete, true)]
    [Arguments(6, 6, 0, QuestObjectiveStatus.NotReady, false)]
    public async Task RunComponents_QuestWithScore_CountsPointsOverAllObjectives(int kills, int throws, int baits, QuestObjectiveStatus status, bool movesOn)
    {
        var template = new QuestTemplate { Id = 5786, Score = 100 };
        foreach (var (count, index) in new[] { (10, 0), (6, 1), (10, 2) })
        {
            var progress = AddComponent(template, (uint)index + 1, QuestComponentKind.Progress);
            progress.ActTemplates.Add(new QuestActObjInteraction(progress) { ActId = (uint)index + 1, Count = count, ThisComponentObjectiveIndex = (byte)index });
        }
        AddComponent(template, 4, QuestComponentKind.Ready);
        var quest = new Quest(template, new CharacterMock { Id = 1, Name = "Ash" }, Mock.Of<IQuestManager>().Object, Mock.Of<ITaskManager>().Object,
            Mock.Of<ISkillManager>().Object, Mock.Of<IExpressTextManager>().Object, Mock.Of<IWorldManager>().Object);
        (quest.Objectives[0], quest.Objectives[1], quest.Objectives[2]) = (kills, throws, baits);

        await Assert.That(quest.QuestSteps[QuestComponentKind.Progress].RunComponents()).IsEqualTo(movesOn);
        await Assert.That(quest.GetQuestObjectiveStatus()).IsEqualTo(status);
    }

    [Test]
    // An Unfinished Mission (1351) needs one skeleton and names the eight bones it is made of
    [Arguments(0, 1, 1, true)]
    [Arguments(0, 1, 0, false)]
    // Three flowers of 7820 are no more than 30 of 100 points
    [Arguments(100, 10, 3, false)]
    [Arguments(100, 10, 10, true)]
    public async Task RunComponents_HelperItemNextToTask_OnlyTheTaskCounts(int score, int count, int done, bool movesOn)
    {
        var template = new QuestTemplate { Id = 1351, Score = score };
        var progress = AddComponent(template, 1, QuestComponentKind.Progress);
        var helper = new QuestActEtcItemObtain(progress) { ActId = 2, Count = 8 };
        progress.ActTemplates.Add(new QuestActObjInteraction(progress) { ActId = 1, Count = count, ThisComponentObjectiveIndex = 0 });
        progress.ActTemplates.Add(helper);
        AddComponent(template, 2, QuestComponentKind.Ready);
        var quest = new Quest(template, new CharacterMock { Id = 1, Name = "Ash" }, Mock.Of<IQuestManager>().Object, Mock.Of<ITaskManager>().Object,
            Mock.Of<ISkillManager>().Object, Mock.Of<IExpressTextManager>().Object, Mock.Of<IWorldManager>().Object);
        quest.Objectives[0] = done;

        await Assert.That(helper.CountsAsAnObjective).IsFalse();
        await Assert.That(quest.QuestSteps[QuestComponentKind.Progress].RunComponents()).IsEqualTo(movesOn);
    }

    [Test]
    public async Task RunCurrentStep_FinishedHunt_TellsTheClientOnceWithTheFinishedComponent()
    {
        var template = new QuestTemplate { Id = 60 };
        var progress = AddComponent(template, 964, QuestComponentKind.Progress);
        progress.ActTemplates.Add(new QuestActObjInteraction(progress) { ActId = 1, Count = 1, ThisComponentObjectiveIndex = 0 });
        var ready = AddComponent(template, 965, QuestComponentKind.Ready);
        ready.ActTemplates.Add(new QuestActConReportNpc(ready) { ActId = 2, NpcId = 611 });
        var sent = new List<(uint Component, QuestStatus Status, int Done)>();
        Quest quest = null;
        var owner = new CharacterMock { Id = 1, Name = "Ash" };
        owner.Connection = new GameConnection(new BotSession
        {
            SkipEncoding = true,
            PacketObserver = packet =>
            {
                if (packet is SCQuestContextUpdatedPacket)
                    sent.Add(((uint)s_componentId.GetValue(packet)!, quest.Status, quest.Objectives[0]));
            }
        });
        quest = new Quest(template, owner, Mock.Of<IQuestManager>().Object, Mock.Of<ITaskManager>().Object,
            Mock.Of<ISkillManager>().Object, Mock.Of<IExpressTextManager>().Object, Mock.Of<IWorldManager>().Object)
        {
            Step = QuestComponentKind.Progress,
            Status = QuestStatus.Progress
        };

        quest.Objectives[0] = 1;
        quest.RunCurrentStep();
        quest.RunCurrentStep();

        await Assert.That(sent).IsEquivalentTo([(964u, QuestStatus.Ready, 1)]);

        // Anything new is still reported
        quest.Objectives[0] = 2;
        quest.RunCurrentStep();

        await Assert.That(sent.Count).IsEqualTo(2);
    }

    [Test]
    // Carnage in the Couloir (1633) reaches its 100 points with any mix of its three tasks
    [Arguments(4, 0, 2)]
    [Arguments(1, 6, 2)]
    public async Task RunCurrentStep_EarlyHandInWithSeveralTasks_NamesAComponentWhenItBecomesReady(int hunt, int camps, int balon)
    {
        var template = new QuestTemplate { Id = 1633, LetItDone = true, Score = 100 };
        foreach (var (id, count, index) in new[] { (7932u, 10, 0), (21026u, 5, 1), (21027u, 30, 2) })
        {
            var progress = AddComponent(template, id, QuestComponentKind.Progress);
            progress.ActTemplates.Add(new QuestActObjInteraction(progress) { ActId = id, Count = count, ThisComponentObjectiveIndex = (byte)index });
        }
        AddComponent(template, 7933, QuestComponentKind.Ready);
        var sent = new List<(uint Component, QuestStatus Status)>();
        Quest quest = null;
        var owner = new CharacterMock { Id = 1, Name = "Ash" };
        owner.Connection = new GameConnection(new BotSession
        {
            SkipEncoding = true,
            PacketObserver = packet =>
            {
                if (packet is SCQuestContextUpdatedPacket)
                    sent.Add(((uint)s_componentId.GetValue(packet)!, quest.Status));
            }
        });
        quest = new Quest(template, owner, Mock.Of<IQuestManager>().Object, Mock.Of<ITaskManager>().Object,
            Mock.Of<ISkillManager>().Object, Mock.Of<IExpressTextManager>().Object, Mock.Of<IWorldManager>().Object)
        {
            Step = QuestComponentKind.Progress,
            Status = QuestStatus.Progress
        };

        quest.Objectives[0] = 1;
        quest.RunCurrentStep();
        (quest.Objectives[0], quest.Objectives[1], quest.Objectives[2]) = (hunt, camps, balon);
        quest.RunCurrentStep();
        quest.Objectives[0]++;
        quest.RunCurrentStep();

        await Assert.That(quest.Step).IsEqualTo(QuestComponentKind.Progress);
        await Assert.That(sent[0]).IsEqualTo((0u, QuestStatus.Progress));
        await Assert.That(sent[1]).IsEqualTo((7932u, QuestStatus.Ready));
        // More kills after that are ordinary progress
        await Assert.That(sent[2]).IsEqualTo((0u, QuestStatus.Ready));
    }

    private QuestComponentTemplate AddComponent(QuestTemplate template, uint id, QuestComponentKind kind)
    {
        var component = new QuestComponentTemplate(template) { Id = id, KindId = kind };
        template.Components[id] = component;
        _components[id] = component;
        return component;
    }
}
