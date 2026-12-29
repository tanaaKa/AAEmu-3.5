using System.Runtime.CompilerServices;

using AAEmu.Commons.IO;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.Id;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game;
using AAEmu.Game.Models.Game.Achievement;
using AAEmu.Game.Models.Game.Achievement.Enums;
using AAEmu.Game.Models.Game.Bots;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Faction;
using AAEmu.Game.Models.Game.InstantGame;
using AAEmu.Game.Models.Game.InstantGame.Static;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Containers;
using AAEmu.Game.Models.Game.Items.Templates;
using AAEmu.Game.Models.Game.Mails;
using AAEmu.Game.Models.StaticValues;
using AAEmu.Game.Core.Network.Connections;
using AAEmu.UnitTests.Utils;
using AAEmu.UnitTests.Utils.Mocks;

using Microsoft.Data.Sqlite;

namespace AAEmu.UnitTests.Game.Models.Achievement;

/// <summary>
/// Earns the achievements of the shipped database and looks for their items in the bag or in the mailbox
/// </summary>
[NotInParallel]
public sealed class AchievementRewardTests
{
    private readonly AchievementManager _manager = AchievementManager.Instance;
    private readonly SingletonScope _scope = new();
    private readonly Dictionary<uint, ItemTemplate> _templates = [];
    private AchievementGameData _data;
    private MailManager _mails;

    [Before(Test)]
    public void SetUp()
    {
        using var compact = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(FileManager.AppPath, "Data", "compact.sqlite3"),
            Mode = SqliteOpenMode.ReadOnly
        }.ConnectionString);
        compact.Open();
        _data = _scope.Install(new AchievementGameData());
        _data.Load(compact, compact);
        _data.PostLoad();

        using var command = compact.CreateCommand();
        command.CommandText = "SELECT DISTINCT i.id, i.max_stack_size, i.pickup_limit, i.fixed_grade FROM items i JOIN achievements a ON a.item_id = i.id";
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var id = (uint)reader.GetInt32(0);
            _templates[id] = new ItemTemplate { Id = id, MaxCount = reader.GetInt32(1), PickupLimit = reader.GetInt32(2), FixedGrade = reader.GetInt32(3) };
        }

        _scope.Install(new WorldManager(null, null, null, null, null));
        _scope.Install(new QuestManager(null, null));
        var nextId = 1000u;
        var itemIds = Mock.Of<IItemIdManager>();
        itemIds.GetNextId().Returns(() => nextId++);
        var items = new ItemManager(null, itemIds.Object, null, null, null, null);
        SingletonScope.SetField(items, "_templates", _templates);
        SingletonScope.SetField(items, "_removedItems", new List<ulong>());
        SingletonScope.SetField(items, "_allItems", new Dictionary<ulong, Item>());
        _scope.Install(items);
        var names = _scope.Install(new NameManager());
        names.Load([], [], []);
        names.AddCharacter(1, "Tester", 1);
        var mailIds = Mock.Of<IMailIdManager>();
        mailIds.GetNextId().Returns(() => nextId++);
        _mails = _scope.Install(new MailManager(mailIds.Object, names, Mock.Of<IItemManager>().Object, Mock.Of<ITaskManager>().Object,
            Mock.Of<IWorldManager>().Object, new Lazy<IHousingManager>(() => Mock.Of<IHousingManager>().Object), Mock.Of<ILocalizationManager>().Object));
    }

    [After(Test)]
    public void TearDown() => _scope.Dispose();

    [Test]
    public async Task EveryRewardedAchievement_PutsItsItemInTheBag()
    {
        var unpaid = new List<uint>();
        var paid = 0;
        foreach (var achievement in _data.AllAchievements.Where(row => row.ItemId > 0 && row.AchievementObjectives.Count > 0))
        {
            var character = MakeCharacter(50);
            foreach (var required in _data.GetPrerequisites(achievement.Id))
                character.Achievements.Complete(required, DateTime.UtcNow);
            foreach (var objective in achievement.AchievementObjectives)
                character.Records.Report(objective.RecordId, Math.Max(1, (int)achievement.CompleteNum));

            _manager.Refresh(character, achievement.Id);

            if (character.Achievements.IsComplete(achievement.Id) && Count(character, achievement.ItemId) == achievement.ItemNum)
                paid++;
            else
                unpaid.Add(achievement.Id);
        }

        await Assert.That(string.Join(",", unpaid)).IsEqualTo(string.Empty);
        await Assert.That(paid).IsGreaterThan(1400);
    }

    [Test]
    [Arguments(0, 36007u)]
    [Arguments(50, 42474u)]
    public async Task Reward_TheBagRefuses_IsSentByMail(int slots, uint itemId)
    {
        var achievement = _data.AllAchievements.First(row => row.ItemId == itemId);
        var character = MakeCharacter(slots);
        if (slots > 0)
            character.Inventory.Bag.AcquireDefaultItem(AAEmu.Game.Models.Game.Items.Actions.ItemTaskType.Invalid, itemId, 1);
        var before = Count(character, itemId);

        await Assert.That(_manager.Complete(character, achievement.Id)).IsTrue();

        await Assert.That(Count(character, itemId)).IsEqualTo(before);
        var mail = _mails.AllPlayerMails.Values.Single(entry => entry.Body.Attachments.Any(item => item.TemplateId == itemId));
        await Assert.That(mail.Body.Attachments.Sum(item => item.Count)).IsEqualTo((int)achievement.ItemNum);
    }

    [Test]
    public async Task PetLevel_CountsForThePetThatIsNamed()
    {
        var character = MakeCharacter(50);
        foreach (var required in _data.GetPrerequisites(57).Concat(_data.GetPrerequisites(58)))
            character.Achievements.Complete(required, DateTime.UtcNow);

        _manager.ReportPetLevel(character, 11943, 49);
        _manager.ReportPetLevel(character, 11970, 50);
        await Assert.That(character.Achievements.IsComplete(57)).IsFalse();
        _manager.ReportPetLevel(character, 11943, 50);

        await Assert.That(character.Achievements.IsComplete(57)).IsTrue();
        await Assert.That(character.Achievements.IsComplete(58)).IsTrue();
    }

    [Test]
    [Arguments(CharRecordKind.BattleFieldWin, 16u, 1, 3341u)]
    [Arguments(CharRecordKind.BattleFieldLose, 11u, 1, 3361u)]
    [Arguments(CharRecordKind.BattleFieldKill, 16u, 10, 3350u)]
    [Arguments(CharRecordKind.BattleFieldDeath, 11u, 1, 3369u)]
    [Arguments(CharRecordKind.ReportCrime, 2u, 10, 1351u)]
    [Arguments(CharRecordKind.GetLootitem, 18749u, 10, 780u)]
    [Arguments(CharRecordKind.KillSlave, 583u, 1, 2582u)]
    public async Task Event_CountsUntilTheGoalIsReached(CharRecordKind kind, uint subject, int times, uint achievementId)
    {
        var character = MakeCharacter(50);
        foreach (var required in _data.GetPrerequisites(achievementId))
            character.Achievements.Complete(required, DateTime.UtcNow);

        for (var i = 1; i < times; i++)
            _manager.ReportEvent(character, kind, subject);
        await Assert.That(character.Achievements.IsComplete(achievementId)).IsFalse();
        _manager.ReportEvent(character, kind, subject);

        await Assert.That(character.Achievements.IsComplete(achievementId)).IsTrue();
    }

    [Test]
    [Arguments(VictoryState.Win, CharRecordKind.BattleFieldWin)]
    [Arguments(VictoryState.Lose, CharRecordKind.BattleFieldLose)]
    [Arguments(VictoryState.Draw, CharRecordKind.BattleFieldDraw)]
    public async Task ArenaResult_HasItsOwnRecord(VictoryState state, CharRecordKind kind)
    {
        await Assert.That(InstantGame.RecordOf(state)).IsEqualTo(kind);
    }

    [Test]
    public async Task Standing_CountsTrialsVerdictsLeadershipAndPirates()
    {
        var character = MakeCharacter(50);
        foreach (var required in _data.GetPrerequisites(2067).Concat(_data.GetPrerequisites(2467)))
            character.Achievements.Complete(required, DateTime.UtcNow);
        character.JuryPoint = 1;
        character.LeadershipPoint = 49;
        _manager.ReportStanding(character);
        await Assert.That(character.Achievements.IsComplete(2067)).IsFalse();
        await Assert.That(character.Achievements.IsComplete(2467)).IsFalse();

        character.JuryPoint = 2;
        character.AcceptGuiltyCount = 1;
        character.NotGuiltyCount = 1;
        character.Faction = new SystemFaction { Id = FactionsEnum.Pirate };
        _manager.ReportLeadership(character, 1);
        _manager.ReportStanding(character);

        foreach (var achievementId in new uint[] { 2067, 2467, 1364, 1368, 1379 })
            await Assert.That(character.Achievements.IsComplete(achievementId)).IsTrue();
    }

    [Test]
    public async Task RepeatableQuest_CountsEveryTimeItIsHandedIn()
    {
        var character = MakeCharacter(50);
        character.IsOnline = true;

        for (var i = 0; i < 3; i++)
            character.Quests.SetCompletedQuestFlag(8000098, true, 0, out _);
        character.Quests.SetCompletedQuestFlag(8000098, true);

        await Assert.That(character.Achievements.Amount(8000044)).IsEqualTo(3);
        await Assert.That(Count(character, 8001744)).IsEqualTo(1);
    }

    [Test]
    public async Task QuestsFinishedEarlier_AreCountedAtLogin()
    {
        var character = MakeCharacter(50);
        character.Quests.SetCompletedQuestFlag(8000098, true);
        await Assert.That(character.Achievements.Amount(8000044)).IsEqualTo(0);

        _manager.ReportCompletedQuests(character);
        _manager.ReportCompletedQuests(character);

        await Assert.That(character.Achievements.Amount(8000044)).IsEqualTo(1);
    }

    [Test]
    public async Task ItemsFromMail_CountOnceTheyAreTaken_ButNotFromPlayers()
    {
        var goal = _data.GetRecordsOfKind(CharRecordKind.GetItemType).First(row => row.Value2 <= 0 && _data.GetAchievementsWatchingRecord(row.Id).Count > 0);
        var template = new ItemTemplate { Id = (uint)goal.Value1, MaxCount = 100 };
        var character = MakeCharacter(50);

        TakeMail(character, MailType.Normal, template);
        await Assert.That(character.Records.Get(goal.Id)).IsEqualTo(0);
        TakeMail(character, MailType.Charged, template);
        TakeMail(character, MailType.AucBidWin, template);

        await Assert.That(character.Records.Get(goal.Id)).IsEqualTo(6);
        await Assert.That(character.Records.Get(_data.GetRecordsOfKind(CharRecordKind.AuctionBuy).Single().Id)).IsEqualTo(1);
    }

    private static int Count(Character character, uint itemId) =>
        character.Inventory.Bag.Items.Where(item => item.TemplateId == itemId).Sum(item => item.Count);

    private void TakeMail(Character character, MailType type, ItemTemplate template)
    {
        var item = new Item(1ul + (ulong)_mails.AllPlayerMails.Count, template, 3) { SlotType = SlotType.Mail };
        var mail = new BaseMail { MailType = type, Title = "title", ReceiverName = character.Name };
        mail.Header.SenderName = "Someone";
        mail.Header.ReceiverId = character.Id;
        mail.Body.Text = "body";
        mail.Body.SendDate = mail.Body.RecvDate = DateTime.UtcNow.AddMinutes(-1);
        mail.Body.Attachments.Add(item);
        mail.Send();
        character.Mails.GetAttached(mail.Id, true, true, false);
    }

    private static CharacterMock MakeCharacter(int slots)
    {
        var character = new CharacterMock { Id = 1, Name = "Tester", AccountId = 1 };
        character.Connection = new GameConnection(new BotSession { SkipEncoding = true }) { AccountId = 1, ActiveChar = character };
        character.Mails = new CharacterMails(character);
        character.Quests = new CharacterQuests(character);
        character.Inventory = (Inventory)RuntimeHelpers.GetUninitializedObject(typeof(Inventory));
        SingletonScope.SetField(character.Inventory, "<Bag>k__BackingField", new ItemContainer(1, SlotType.Inventory, false, character) { ContainerSize = slots, Owner = character });
        SingletonScope.SetField(character.Inventory, "<MailAttachments>k__BackingField", new ItemContainer(1, SlotType.Mail, false, character) { ContainerSize = 100, Owner = character });
        return character;
    }
}
