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

    private QuestComponentTemplate AddComponent(QuestTemplate template, uint id, QuestComponentKind kind)
    {
        var component = new QuestComponentTemplate(template) { Id = id, KindId = kind };
        template.Components[id] = component;
        _components[id] = component;
        return component;
    }
}
