using System.Reflection;

using AAEmu.Commons.IO;
using AAEmu.Commons.Utils;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.Id;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game.Achievement.Enums;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Chat;
using AAEmu.Game.Models.Game.Items.Templates;
using AAEmu.Game.Models.Game.Team;
using AAEmu.UnitTests.Utils.Mocks;

using Microsoft.Data.Sqlite;

namespace AAEmu.UnitTests.Game.Models.Achievement;

/// <summary>Every tier of the Adventurer's Guide, played through with the shipped database.</summary>
[NotInParallel]
public class AdventurerGuideTests
{
    private static readonly FieldInfo s_quests = typeof(Singleton<QuestManager>).GetField("s_instance", BindingFlags.Static | BindingFlags.NonPublic)!;
    private static readonly FieldInfo s_items = typeof(Singleton<ItemManager>).GetField("s_instance", BindingFlags.Static | BindingFlags.NonPublic)!;
    private static readonly FieldInfo s_instance = typeof(Singleton<AchievementGameData>).GetField("s_instance", BindingFlags.Static | BindingFlags.NonPublic)!;
    private readonly AchievementManager _manager = AchievementManager.Instance;
    private readonly CharacterMock _character = new() { Id = 1, Name = "Tester", Level = 55 };
    private object _previous;
    private object _previousQuests;
    private object _previousItems;

    [Before(Test)]
    public void SetUp()
    {
        using var compact = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(FileManager.AppPath, "Data", "compact.sqlite3"),
            Mode = SqliteOpenMode.ReadOnly
        }.ConnectionString);
        compact.Open();
        var data = new AchievementGameData();
        data.Load(compact, compact);
        data.PostLoad();
        _previous = s_instance.GetValue(null);
        s_instance.SetValue(null, data);
        _previousQuests = s_quests.GetValue(null);
        s_quests.SetValue(null, new QuestManager(null, null));
        var items = new ItemManager(null, Mock.Of<IItemIdManager>().Object, null, null, null, null);
        typeof(ItemManager).GetField("_templates", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(items, new Dictionary<uint, ItemTemplate>());
        _previousItems = s_items.GetValue(null);
        s_items.SetValue(null, items);
    }

    [After(Test)]
    public void RestoreData()
    {
        s_instance.SetValue(null, _previous);
        s_quests.SetValue(null, _previousQuests);
        s_items.SetValue(null, _previousItems);
    }

    [Test]
    public async Task GrandTier()
    {
        _manager.ReportLevel(_character, false);
        _manager.ReportEnrollment(_character, CharRecordKind.EnrollGuild, false);
        ReportGearScore(4000);
        _manager.ReportActability(_character, 6, 10000, false);
        _manager.ReportHousingBuilt(_character, 293, false);
        await Assert.That(_character.Achievements.IsComplete(9000026)).IsFalse();
        _manager.ReportItemAcquired(_character, 20134, 0, 1, false);

        await AssertComplete(9000026, 9001458, 2112, 1386, 9000027, 9000028, 2031, 9000029);
    }

    [Test]
    public async Task RareTier()
    {
        _manager.ReportLevel(_character, false);
        _manager.ReportEnrollment(_character, CharRecordKind.EnrollFamily, false);
        TurnPartyIntoRaid(_character, new CharacterMock { Id = 2, Name = "Friend" });
        _manager.ReportNpcKill([_character], 8850, false);
        _manager.ReportActability(_character, 6, 40000, false);
        _manager.ReportHousingBuilt(_character, 89, false);
        _manager.ReportItemAcquired(_character, 23381, 0, 1, false);
        _manager.ReportQuestCompleted(_character, 7152, false);

        await AssertComplete(9000037, 9001478, 2218, 1384, 2081, 9000030, 9000055, 9000038, 2116);
    }

    [Test]
    public async Task ArcaneTier()
    {
        _manager.ReportLevel(_character, false);
        ReportGearScore(4500);
        _manager.ReportActability(_character, 6, 90000, false);
        _manager.ReportQuestCompleted(_character, 8391, false);
        _manager.ReportCrafted(_character, 26059, 2, 1, false);
        _manager.ReportQuestCompleted(_character, 5552, false);
        _manager.ReportItemAcquired(_character, 23618, 0, 1, false);
        _manager.ReportItemAcquired(_character, 40365, 0, 1, false);

        await AssertComplete(9000039, 9001480, 9000031, 9000032, 9000033, 9000034, 9000035, 2064, 9000036);
    }

    [Test]
    public async Task HeroicTier()
    {
        _character.HeirLevel = 1;
        _manager.ReportLevel(_character, false);
        _manager.ReportHeirLevel(_character, false);
        _manager.ReportNpcKill([_character], 8952, false);
        _manager.ReportEnchant(_character, 8, true, false);
        _manager.ReportItemGradeRaised(_character, 38679, 7, 8, false);
        _manager.ReportQuestCompleted(_character, 6572, false);

        await AssertComplete(9000040, 9001481, 3668, 2139, 292, 2702, 2207);
    }

    [Test]
    public async Task Raid_CountsForEverybodyInTheConvertedParty()
    {
        var friend = new CharacterMock { Id = 2, Name = "Friend", Level = 55 };
        _manager.ReportLevel(_character, false);
        _manager.ReportLevel(friend, false);

        TurnPartyIntoRaid(_character, friend);

        await Assert.That(_character.Achievements.IsComplete(2079)).IsTrue();
        await Assert.That(friend.Achievements.IsComplete(2079)).IsTrue();
    }

    private static void TurnPartyIntoRaid(Character owner, Character member)
    {
        var chat = Mock.Of<IChatManager>();
        chat.GetPartyChat(Arg.Any<Team>(), Arg.Any<Character>()).Returns(new ChatChannel { ChatType = ChatType.Party });
        chat.GetRaidChat(Arg.Any<Team>()).Returns(new ChatChannel { ChatType = ChatType.Raid });
        var teamIds = Mock.Of<ITeamIdManager>();
        teamIds.GetNextId().Returns(150u);
        var teams = new TeamManager(Mock.Of<IWorldManager>().Object, chat.Object, teamIds.Object);
        teams.CreateNewTeam(new InvitationTemplate { Owner = owner, Target = member, IsParty = true });
        teams.ConvertToRaid(owner, 150);
    }

    private void ReportGearScore(int score)
    {
        foreach (var record in AchievementGameData.Instance.GetRecordsOfKindAndValue(CharRecordKind.GearScoreReached, score))
            _manager.Report(_character, record.Id, 1, false);
    }

    private async Task AssertComplete(uint tier, uint kit, params uint[] goals)
    {
        foreach (var goal in goals)
            await Assert.That(_character.Achievements.IsComplete(goal)).IsTrue().Because($"goal {goal} was reached");
        await Assert.That(_character.Achievements.IsComplete(tier)).IsTrue();
        await Assert.That(AchievementGameData.Instance.GetAchievement(tier).ItemId).IsEqualTo(kit);
    }
}
