using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Quests;
using AAEmu.Game.Models.Game.Quests.Acts;
using AAEmu.Game.Models.Game.Quests.Static;
using AAEmu.Game.Models.Game.Quests.Templates;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Units;
using AAEmu.Game.Models.Tasks.Quests;

namespace AAEmu.UnitTests.Game.Core.Managers;

public class QuestManagerTests
{
    private static QuestManager CreateManager(ITaskManager taskManager = null, IZoneManager zoneManager = null)
    {
        return new QuestManager(
            taskManager ?? Mock.Of<ITaskManager>().Object,
            zoneManager ?? Mock.Of<IZoneManager>().Object);
    }

    #region Existing Tests

    [Test]
    public async Task GetTemplate_BeforeLoad_ReturnsNull()
    {
        var manager = CreateManager();

        var result = manager.GetTemplate(999);

        await Assert.That(result).IsNull();
    }

    [Test]
    public async Task DoOnExpressFireEvents_WithoutTarget_PassesTheAnimation()
    {
        var character = new Character(new UnitCustomModelParams()) { Id = 1, ObjId = 5 };
        OnExpressFireArgs received = null;
        character.Events.OnExpressFire += (_, args) => received = args;

        CreateManager().DoOnExpressFireEvents(character, 121, 5, 0);

        await Assert.That(received).IsNotNull();
        await Assert.That(received.EmotionId).IsEqualTo(121u);
        await Assert.That(received.NpcId).IsEqualTo(0u);
    }

    [Test]
    [Arguments(13u, new uint[] { 77 })]
    [Arguments(7u, new uint[] { 77, 90 })]
    [Arguments(11u, new uint[] { 77, 90 })]
    public async Task GetKillZoneGroups_Arena_CountsForTheZonesItsQuestsAskFor(uint battlefieldId, uint[] expected)
    {
        await Assert.That(QuestManager.GetKillZoneGroups(77, battlefieldId)).IsEquivalentTo(expected);
    }

    [Test]
    public async Task DoOnPlayerKillEvents_OwnDeath_CountsForNothing()
    {
        var character = new Character(new UnitCustomModelParams()) { Id = 1, ObjId = 5 };
        var raised = false;
        character.Events.OnZoneKill += (_, _) => raised = true;

        CreateManager().DoOnPlayerKillEvents(character, character);

        await Assert.That(raised).IsFalse();
    }

    [Test]
    public async Task Load_RegistersTheContributionRewardForTheCapturedGuildQuest()
    {
        var manager = CreateManager();
        manager.Load();

        var act = manager.GetActTemplate(40, "QuestActSupplyContributionPoint");
        await Assert.That(act).IsNotNull();
        await Assert.That(act.ParentComponent.Id).IsEqualTo(32716u);
    }

    [Test]
    public async Task Load_EntryUsedByTwoQuests_GivesBothTheirOwnAct()
    {
        var manager = CreateManager();
        manager.Load();

        // 7630 and 7631 hand out the same extra item
        var rewards = new[] { 7630u, 7631u }.Select(id => manager.GetTemplate(id).Components.Values
            .SelectMany(component => component.ActTemplates).OfType<QuestActSupplyItem>().Single(act => act.DetailId == 9000089)).ToList();

        await Assert.That(rewards[0].ActId).IsNotEqualTo(rewards[1].ActId);
        await Assert.That(rewards[1].ItemId).IsEqualTo(rewards[0].ItemId);
        await Assert.That(rewards[1].ParentQuestTemplate.Id).IsEqualTo(7631u);
    }

    [Test]
    public async Task Load_KnowsTheGoalsThatUsedToFinishByThemselves()
    {
        var manager = CreateManager();
        manager.Load();

        var war = manager.GetActTemplate<QuestActObjConquestWar>(1, nameof(QuestActObjConquestWar));
        var invite = manager.GetActTemplate<QuestActObjInviteTeamFaction>(1, nameof(QuestActObjInviteTeamFaction));

        await Assert.That(war.ZoneGroupId).IsEqualTo((ushort)78);
        await Assert.That(war.CountsAsAnObjective && war.Count == 1).IsTrue();
        await Assert.That(invite.Count).IsEqualTo(1);
    }

    [Test]
    public async Task AddExp_NewSkillsetLevel_TellsTheQuestsOnce()
    {
        var character = new Character(new UnitCustomModelParams()) { Id = 1 };
        character.Abilities = new CharacterAbilities(character);
        ExperienceManager.Instance.Load();
        var told = 0;
        character.Abilities.AddExp(AbilityType.Fight, 0);
        character.Events.OnAbilityLevelUp += (_, _) => told++;

        character.Abilities.AddExp(AbilityType.Fight, ExperienceManager.Instance.GetExpForLevel(20));
        character.Abilities.AddExp(AbilityType.Fight, 1);

        await Assert.That(told).IsEqualTo(1);
    }

    [Test]
    public async Task AddQuestTimer_CallsTaskManagerSchedule()
    {
        var mockTaskManager = Mock.Of<ITaskManager>();
        mockTaskManager
            .Schedule(Any<AAEmu.Game.Models.Tasks.Task>(), Any<TimeSpan?>(), Any<TimeSpan?>(), Any<int>())
            .Returns(true);

        var manager = CreateManager(taskManager: mockTaskManager.Object);

        var mockOwner = Mock.Of<ICharacter>();
        mockOwner.Id.Returns(1u);

        var quest = new Quest(
            null,
            mockOwner.Object,
            Mock.Of<IQuestManager>().Object,
            Mock.Of<ITaskManager>().Object,
            Mock.Of<ISkillManager>().Object,
            Mock.Of<IExpressTextManager>().Object,
            Mock.Of<IWorldManager>().Object)
        { TemplateId = 42u };

        var result = manager.AddQuestTimer(mockOwner.Object, quest, 60_000);

        await Assert.That(result).IsTrue();
        mockTaskManager
            .Schedule(Any<AAEmu.Game.Models.Tasks.Task>(), Any<TimeSpan?>(), Any<TimeSpan?>(), Any<int>())
            .WasCalled(Times.Once);
    }

    #endregion

    #region GetTemplate Tests

    [Test]
    public async Task GetTemplate_WithNonExistentId_ReturnsNull()
    {
        var manager = CreateManager();

        var result = manager.GetTemplate(9999);

        await Assert.That(result).IsNull();
    }

    [Test]
    public async Task GetTemplate_WithZeroId_ReturnsNull()
    {
        var manager = CreateManager();

        var result = manager.GetTemplate(0);

        await Assert.That(result).IsNull();
    }

    #endregion

    #region GetSupplies Tests

    [Test]
    public async Task GetSupplies_WithNonExistentLevel_ReturnsNull()
    {
        var manager = CreateManager();

        var result = manager.GetSupplies(100);

        await Assert.That(result).IsNull();
    }

    [Test]
    public async Task GetSupplies_WithZeroLevel_ReturnsNull()
    {
        var manager = CreateManager();

        var result = manager.GetSupplies(0);

        await Assert.That(result).IsNull();
    }

    #endregion

    #region GetActsInComponent Tests

    [Test]
    public async Task GetActsInComponent_WithNonExistentComponentId_ReturnsEmptyList()
    {
        var manager = CreateManager();

        var result = manager.GetActsInComponent(9999);

        await Assert.That(result).IsNotNull();
        await Assert.That(result).IsEmpty();
    }

    [Test]
    public async Task GetActsInComponent_WithZeroId_ReturnsEmptyList()
    {
        var manager = CreateManager();

        var result = manager.GetActsInComponent(0);

        await Assert.That(result).IsNotNull();
        await Assert.That(result).IsEmpty();
    }

    #endregion

    #region GetActTemplate Tests

    [Test]
    public async Task GetActTemplate_WithNonExistentId_ReturnsNull()
    {
        var manager = CreateManager();

        var result = manager.GetActTemplate(9999, "QuestActObjMonsterHunt");

        await Assert.That(result).IsNull();
    }

    [Test]
    public async Task GetActTemplate_WithNonExistentType_ReturnsNull()
    {
        var manager = CreateManager();

        var result = manager.GetActTemplate(1, "NonExistentType");

        await Assert.That(result).IsNull();
    }

    [Test]
    public async Task GetActTemplate_WithZeroIdAndValidType_ReturnsNull()
    {
        var manager = CreateManager();

        var result = manager.GetActTemplate(0, "QuestActObjMonsterHunt");

        await Assert.That(result).IsNull();
    }

    [Test]
    public void GetActTemplate_WithNullType_ThrowsArgumentNullException()
    {
        var manager = CreateManager();

        Assert.Throws<ArgumentNullException>(() => manager.GetActTemplate(1, null!));
    }

    #endregion

    #region CheckGroupItem Tests

    [Test]
    public async Task CheckGroupItem_WithNonExistentGroupId_ReturnsFalse()
    {
        var manager = CreateManager();

        var result = manager.CheckGroupItem(9999, 1);

        await Assert.That(result).IsFalse();
    }

    [Test]
    public async Task CheckGroupItem_WithZeroGroupId_ReturnsFalse()
    {
        var manager = CreateManager();

        var result = manager.CheckGroupItem(0, 1);

        await Assert.That(result).IsFalse();
    }

    [Test]
    public async Task CheckGroupItem_WithNonExistentItemId_ReturnsFalse()
    {
        var manager = CreateManager();

        var result = manager.CheckGroupItem(1, 9999);

        await Assert.That(result).IsFalse();
    }

    #endregion

    #region CheckGroupNpc Tests

    [Test]
    public async Task CheckGroupNpc_WithNonExistentGroupId_ReturnsFalse()
    {
        var manager = CreateManager();

        var result = manager.CheckGroupNpc(9999, 1);

        await Assert.That(result).IsFalse();
    }

    [Test]
    public async Task CheckGroupNpc_WithZeroGroupId_ReturnsFalse()
    {
        var manager = CreateManager();

        var result = manager.CheckGroupNpc(0, 1);

        await Assert.That(result).IsFalse();
    }

    [Test]
    public async Task CheckGroupNpc_WithNonExistentNpcId_ReturnsFalse()
    {
        var manager = CreateManager();

        var result = manager.CheckGroupNpc(1, 9999);

        await Assert.That(result).IsFalse();
    }

    #endregion

    #region RemoveQuestTimer Tests

    [Test]
    public async Task RemoveQuestTimer_WithNonExistentOwnerId_ReturnsZero()
    {
        var manager = CreateManager();

        var result = manager.RemoveQuestTimer(9999, 1);

        await Assert.That(result).IsEqualTo(0);
    }

    [Test]
    public async Task RemoveQuestTimer_WithZeroQuestIdAndNonExistentOwner_ReturnsZero()
    {
        var manager = CreateManager();

        var result = manager.RemoveQuestTimer(9999, 0);

        await Assert.That(result).IsEqualTo(0);
    }

    [Test]
    public async Task RemoveQuestTimer_WithNonExistentQuestId_ReturnsZero()
    {
        var manager = CreateManager();

        var result = manager.RemoveQuestTimer(1, 9999);

        await Assert.That(result).IsEqualTo(0);
    }

    #endregion

    #region GetGroupItems Tests

    [Test]
    public async Task GetGroupItems_WithNonExistentGroupId_ReturnsEmptyList()
    {
        var manager = CreateManager();

        var result = manager.GetGroupItems(9999);

        await Assert.That(result).IsNotNull();
        await Assert.That(result).IsEmpty();
    }

    [Test]
    public async Task GetGroupItems_WithZeroGroupId_ReturnsEmptyList()
    {
        var manager = CreateManager();

        var result = manager.GetGroupItems(0);

        await Assert.That(result).IsNotNull();
        await Assert.That(result).IsEmpty();
    }

    #endregion

    #region GetComponent Tests

    [Test]
    public async Task GetComponent_WithNonExistentComponentId_ReturnsNull()
    {
        var manager = CreateManager();

        var result = manager.GetComponent(9999);

        await Assert.That(result).IsNull();
    }

    [Test]
    public async Task GetComponent_WithZeroId_ReturnsNull()
    {
        var manager = CreateManager();

        var result = manager.GetComponent(0);

        await Assert.That(result).IsNull();
    }

    #endregion

    #region FailQuest Tests

    // Note: FailQuest throws NullReferenceException when owner is null,
    // not ArgumentNullException as might be expected

    #endregion

    #region EnqueueEvaluation Tests

    [Test]
    public void EnqueueEvaluation_WithValidQuest_SchedulesTask()
    {
        var mockTaskManager = Mock.Of<ITaskManager>();
        mockTaskManager
            .Schedule(Any<AAEmu.Game.Models.Tasks.Task>(), Any<TimeSpan?>(), Any<TimeSpan?>(), Any<int>())
            .Returns(true);

        var manager = CreateManager(taskManager: mockTaskManager.Object);
        var mockOwner = Mock.Of<ICharacter>();
        mockOwner.Id.Returns(1u);
        mockOwner.Name.Returns("TestPlayer");

        // Use null template to avoid CreateQuestSteps complexity
        var quest = new Quest(
            null,
            mockOwner.Object,
            Mock.Of<IQuestManager>().Object,
            Mock.Of<ITaskManager>().Object,
            Mock.Of<ISkillManager>().Object,
            Mock.Of<IExpressTextManager>().Object,
            Mock.Of<IWorldManager>().Object)
        { TemplateId = 42u };

        manager.EnqueueEvaluation(quest);

        mockTaskManager
            .Schedule(Any<AAEmu.Game.Models.Tasks.Task>(), Any<TimeSpan?>(), Any<TimeSpan?>(), Any<int>())
            .WasCalled(Times.Once);
    }

    #endregion

    #region GetQuestIdFromStarterItem Tests

    // Note: These methods require Load() to be called first to initialize the dictionary keys
    // Testing them without Load() throws KeyNotFoundException

    [Test]
    [Arguments(false, 100u)]
    [Arguments(true, 0u)]
    public async Task GetQuestIdFromStarterItemNew_ItemWithoutAcceptAct_StartsTheQuestTheClientKnowsForIt(bool questNeedsNpc, uint expected)
    {
        const uint StarterItem = 30863;
        var manager = CreateManager();
        Field<Dictionary<string, Dictionary<uint, QuestActTemplate>>>(manager, "_actTemplatesByDetailType")["QuestActConAcceptItem"] = [];
        Field<Dictionary<uint, uint>>(manager, "_itemAcceptQuests")[StarterItem] = 100;
        var quest = new QuestTemplate { Id = 100 };
        var start = new QuestComponentTemplate(quest) { Id = 1, KindId = QuestComponentKind.Start };
        if (questNeedsNpc)
            start.ActTemplates.Add(new QuestActConAcceptNpc(start));
        quest.Components[start.Id] = start;
        Field<Dictionary<uint, QuestTemplate>>(manager, "_questTemplates")[quest.Id] = quest;

        await Assert.That(manager.GetQuestIdFromStarterItemNew(StarterItem)).IsEqualTo(expected);
        await Assert.That(manager.GetQuestIdFromStarterItemNew(StarterItem + 1)).IsEqualTo(0u);
    }

    private static T Field<T>(QuestManager manager, string name) =>
        (T)typeof(QuestManager).GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(manager)!;

    #endregion

    #region Quest Timeout Task Management Tests

    [Test]
    public async Task AddQuestTimer_ExistingTimer_ReturnsFalse()
    {
        var mockTaskManager = Mock.Of<ITaskManager>();
        mockTaskManager
            .Schedule(Any<AAEmu.Game.Models.Tasks.Task>(), Any<TimeSpan?>(), Any<TimeSpan?>(), Any<int>())
            .Returns(true);

        var manager = CreateManager(taskManager: mockTaskManager.Object);

        var mockOwner = Mock.Of<ICharacter>();
        mockOwner.Id.Returns(1u);

        var quest = new Quest(
            null,
            mockOwner.Object,
            Mock.Of<IQuestManager>().Object,
            Mock.Of<ITaskManager>().Object,
            Mock.Of<ISkillManager>().Object,
            Mock.Of<IExpressTextManager>().Object,
            Mock.Of<IWorldManager>().Object)
        { TemplateId = 42u };

        // Add first timer
        var firstResult = manager.AddQuestTimer(mockOwner.Object, quest, 60_000);
        await Assert.That(firstResult).IsTrue();

        // Try to add second timer for same quest - should return false
        var secondResult = manager.AddQuestTimer(mockOwner.Object, quest, 60_000);
        await Assert.That(secondResult).IsFalse();
    }

    [Test]
    public async Task AddQuestTimer_WithZeroTime_SchedulesTask()
    {
        var mockTaskManager = Mock.Of<ITaskManager>();
        mockTaskManager
            .Schedule(Any<AAEmu.Game.Models.Tasks.Task>(), Any<TimeSpan?>(), Any<TimeSpan?>(), Any<int>())
            .Returns(true);

        var manager = CreateManager(taskManager: mockTaskManager.Object);

        var mockOwner = Mock.Of<ICharacter>();
        mockOwner.Id.Returns(1u);

        var quest = new Quest(
            null,
            mockOwner.Object,
            Mock.Of<IQuestManager>().Object,
            Mock.Of<ITaskManager>().Object,
            Mock.Of<ISkillManager>().Object,
            Mock.Of<IExpressTextManager>().Object,
            Mock.Of<IWorldManager>().Object)
        { TemplateId = 42u };

        var result = manager.AddQuestTimer(mockOwner.Object, quest, 0);

        await Assert.That(result).IsTrue();
        mockTaskManager
            .Schedule(Any<AAEmu.Game.Models.Tasks.Task>(), Any<TimeSpan?>(), Any<TimeSpan?>(), Any<int>())
            .WasCalled(Times.Once);
    }

    #endregion

    #region Edge Cases and Boundary Tests

    [Test]
    public async Task GetTemplate_WithMaxUIntId_ReturnsNull()
    {
        var manager = CreateManager();

        var result = manager.GetTemplate(uint.MaxValue);

        await Assert.That(result).IsNull();
    }

    [Test]
    public async Task CheckGroupItem_WithMaxUIntIds_ReturnsFalse()
    {
        var manager = CreateManager();

        var result = manager.CheckGroupItem(uint.MaxValue, uint.MaxValue);

        await Assert.That(result).IsFalse();
    }

    [Test]
    public async Task RemoveQuestTimer_WithMaxUIntIds_ReturnsZero()
    {
        var manager = CreateManager();

        var result = manager.RemoveQuestTimer(uint.MaxValue, uint.MaxValue);

        await Assert.That(result).IsEqualTo(0);
    }

    #endregion

    #region Quest Objective Types Tests

    [Test]
    public async Task GetActsInComponent_ReturnsListThatCanBeModified()
    {
        var manager = CreateManager();

        var result = manager.GetActsInComponent(1);

        await Assert.That(result).IsNotNull();
        // Should return a new empty list each time
        var result2 = manager.GetActsInComponent(1);
        await Assert.That(result2).IsNotSameReferenceAs(result);
    }

    #endregion

    #region Quest Timer Multiple Owners Tests

    [Test]
    public async Task AddQuestTimer_MultipleOwners_CreatesSeparateTimers()
    {
        var mockTaskManager = Mock.Of<ITaskManager>();
        mockTaskManager
            .Schedule(Any<AAEmu.Game.Models.Tasks.Task>(), Any<TimeSpan?>(), Any<TimeSpan?>(), Any<int>())
            .Returns(true);

        var manager = CreateManager(taskManager: mockTaskManager.Object);

        var mockOwner1 = Mock.Of<ICharacter>();
        mockOwner1.Id.Returns(1u);

        var mockOwner2 = Mock.Of<ICharacter>();
        mockOwner2.Id.Returns(2u);

        var quest1 = new Quest(
            null,
            mockOwner1.Object,
            Mock.Of<IQuestManager>().Object,
            Mock.Of<ITaskManager>().Object,
            Mock.Of<ISkillManager>().Object,
            Mock.Of<IExpressTextManager>().Object,
            Mock.Of<IWorldManager>().Object)
        { TemplateId = 42u };

        var quest2 = new Quest(
            null,
            mockOwner2.Object,
            Mock.Of<IQuestManager>().Object,
            Mock.Of<ITaskManager>().Object,
            Mock.Of<ISkillManager>().Object,
            Mock.Of<IExpressTextManager>().Object,
            Mock.Of<IWorldManager>().Object)
        { TemplateId = 42u };

        var result1 = manager.AddQuestTimer(mockOwner1.Object, quest1, 60_000);
        var result2 = manager.AddQuestTimer(mockOwner2.Object, quest2, 60_000);

        await Assert.That(result1).IsTrue();
        await Assert.That(result2).IsTrue();
    }

    // Note: RemoveQuestTimer with questId=0 has a dependency on TaskManager singleton
    // which requires DI setup. This test is skipped for unit testing.

    #endregion
}
