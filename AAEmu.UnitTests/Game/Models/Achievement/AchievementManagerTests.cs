#nullable enable

using System.Reflection;

using AAEmu.Commons.Utils;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game.Achievement;
using AAEmu.UnitTests.Utils.Mocks;

using Microsoft.Data.Sqlite;

namespace AAEmu.UnitTests.Game.Models.Achievement;

/// <summary>
/// The manager against the shipped 3.5 rows: 1651/1652, objectives 3055/3056, record 2867
/// (WinDuel) and the pre_completed_achievements row 333 that gates 1652 on 1651.
/// </summary>
[NotInParallel]
public class AchievementManagerTests
{
    private const uint WinDuelRecordId = 2867;
    private const uint FirstTierId = 1651;
    private const uint SecondTierId = 1652;

    [Test]
    [Arguments(1, 1, false)]
    [Arguments(2, 2, false)]
    [Arguments(3, 3, true)]
    public async Task ReportDuelWon_AccumulatesUntilTheAuthoredThreshold(int wins, int expectedAmount,
        bool firstTierComplete)
    {
        using var scope = new AchievementDataScope();
        var character = new CharacterMock { Id = 1, Name = "Tester" };
        var manager = AchievementManager.Instance;

        for (var i = 0; i < wins; i++)
            manager.ReportDuelWon(character, sendPackets: false);

        await Assert.That(character.Records.Get(WinDuelRecordId)).IsEqualTo(wins);
        await Assert.That(character.Achievements.Amount(FirstTierId)).IsEqualTo(expectedAmount);
        await Assert.That(character.Achievements.IsComplete(FirstTierId)).IsEqualTo(firstTierComplete);
    }

    [Test]
    public async Task ThreeDuelWins_CompleteFirstTierAndUnblockTheSecond()
    {
        using var scope = new AchievementDataScope();
        var character = new CharacterMock { Id = 2, Name = "Tester" };
        var manager = AchievementManager.Instance;
        var prerequisites = AchievementGameData.Instance.GetPrerequisites(SecondTierId);

        await Assert.That(prerequisites.Count).IsEqualTo(1);
        await Assert.That(prerequisites[0]).IsEqualTo(FirstTierId);
        await Assert.That(AchievementRules.PrerequisitesMet(prerequisites, character.Achievements.IsComplete))
            .IsFalse();

        var moved = 0;
        for (var i = 0; i < 3; i++)
            moved += manager.ReportDuelWon(character, sendPackets: false);

        // Both tiers watch record 2867, so each win moves both amounts; the third also completes 1651.
        await Assert.That(moved).IsEqualTo(6);
        await Assert.That(character.Achievements.Amount(FirstTierId)).IsEqualTo(3);
        await Assert.That(character.Achievements.IsComplete(FirstTierId)).IsTrue();
        await Assert.That(character.Achievements.CompletedAt(FirstTierId)).IsNotNull();
        await Assert.That(character.Achievements.Amount(SecondTierId)).IsEqualTo(3);
        await Assert.That(character.Achievements.IsComplete(SecondTierId)).IsFalse();
        await Assert.That(AchievementRules.PrerequisitesMet(prerequisites, character.Achievements.IsComplete))
            .IsTrue();
    }

    [Test]
    public async Task BuildList_ContainsOnlyTouchedAchievementsInIdOrder()
    {
        using var scope = new AchievementDataScope();
        var character = new CharacterMock { Id = 3, Name = "Tester" };
        var manager = AchievementManager.Instance;

        await Assert.That(manager.BuildList(character).Count).IsEqualTo(0);
        await Assert.That(manager.BuildList(character, includeUntouched: true).Count).IsEqualTo(2);

        for (var i = 0; i < 3; i++)
            manager.ReportDuelWon(character, sendPackets: false);

        var list = manager.BuildList(character);
        await Assert.That(list.Count).IsEqualTo(2);
        await Assert.That(list[0].Id).IsEqualTo(FirstTierId);
        await Assert.That(list[0].Amount).IsEqualTo(3u);
        await Assert.That(list[0].Complete).IsNotEqualTo(default(DateTime));
        await Assert.That(list[1].Id).IsEqualTo(SecondTierId);
        await Assert.That(list[1].Amount).IsEqualTo(3u);
        await Assert.That(list[1].Complete).IsEqualTo(default(DateTime));
    }

    [Test]
    public async Task RefreshAll_CompletesOnceAndDoesNotPayAgain()
    {
        using var scope = new AchievementDataScope();
        var character = new CharacterMock { Id = 4, Name = "Tester" };
        var manager = AchievementManager.Instance;

        // The state after a relog whose records were saved before achievements were: the threshold
        // is already reached but nothing is complete yet.
        character.Records.Report(WinDuelRecordId, 3);

        await Assert.That(manager.RefreshAll(character)).IsEqualTo(1);
        var completedAt = character.Achievements.CompletedAt(FirstTierId);
        await Assert.That(completedAt).IsNotNull();

        await Assert.That(manager.RefreshAll(character)).IsEqualTo(0);
        await Assert.That(character.Achievements.CompletedAt(FirstTierId)).IsEqualTo(completedAt);
        await Assert.That(character.Achievements.Amount(FirstTierId)).IsEqualTo(3);

        // Completion is one-way: a later refresh never reaches the reward branch again. Neither of
        // these 3.5 rows carries an item reward, so no second SCAchievementItemSent can be produced.
        var refresh = manager.Refresh(character, FirstTierId, sendPackets: false);
        await Assert.That(refresh.AmountChanged).IsFalse();
        await Assert.That(refresh.NewlyCompleted).IsFalse();
        await Assert.That(manager.PayReward(character, AchievementGameData.Instance.GetAchievement(FirstTierId)))
            .IsFalse();
    }

    [Test]
    public async Task SecondTier_WaitsForPrerequisiteEvenWhenItsRecordIsFull()
    {
        using var scope = new AchievementDataScope();
        var character = new CharacterMock { Id = 5, Name = "Tester" };
        var manager = AchievementManager.Instance;

        character.Records.Report(WinDuelRecordId, 10);

        var blocked = manager.Refresh(character, SecondTierId, sendPackets: false);
        await Assert.That(blocked.AmountChanged).IsTrue();
        await Assert.That(blocked.NewlyCompleted).IsFalse();
        await Assert.That(character.Achievements.Amount(SecondTierId)).IsEqualTo(10);
        await Assert.That(character.Achievements.IsComplete(SecondTierId)).IsFalse();

        // The GM completion of 1651 also re-evaluates the rows gated by prerequisite 333.
        await Assert.That(manager.Complete(character, FirstTierId)).IsTrue();
        await Assert.That(character.Achievements.IsComplete(SecondTierId)).IsTrue();
        await Assert.That(manager.Complete(character, FirstTierId)).IsFalse();
    }

    [Test]
    public async Task SwitchedOffAchievement_IsNeitherCountedNorListedNorCompleted()
    {
        using var scope = new AchievementDataScope(SwitchedOffRows);
        var character = new CharacterMock { Id = 6, Name = "Tester" };
        var manager = AchievementManager.Instance;

        for (var i = 0; i < 5; i++)
            manager.ReportSkillUsed(character, 12823, sendPackets: false);

        await Assert.That(character.Achievements.IsComplete(2197)).IsFalse();
        await Assert.That(manager.Complete(character, 2197)).IsFalse();
        await Assert.That(manager.BuildList(character, includeUntouched: true).Any(row => row.Id == 2197)).IsFalse();

        // Earned before the achievement was dropped
        character.Achievements.Complete(2197, DateTime.UtcNow);
        await Assert.That(manager.BuildList(character).Any(row => row.Id == 2197)).IsFalse();
    }

    [Test]
    public async Task ActiveAchievement_DoesNotWaitForSwitchedOffOnes()
    {
        using var scope = new AchievementDataScope(SwitchedOffRows);
        var character = new CharacterMock { Id = 7, Name = "Tester" };
        var manager = AchievementManager.Instance;

        for (var i = 0; i < 3; i++)
            manager.ReportDuelWon(character, sendPackets: false);

        // 170 asks for 1651 and 2197, 3637 asks for 2197 to be earned first
        await Assert.That(character.Achievements.IsComplete(170)).IsTrue();
        await Assert.That(character.Achievements.IsComplete(3637)).IsTrue();
    }

    [Test]
    public async Task ReportActability_CountsOnlyTheNamedVocation()
    {
        using var scope = new AchievementDataScope(GuideRows);
        var character = new CharacterMock { Id = 8, Name = "Tester" };
        var manager = AchievementManager.Instance;

        manager.ReportActability(character, 2, 12000, sendPackets: false);
        await Assert.That(character.Achievements.IsComplete(1681)).IsFalse();

        manager.ReportActability(character, 1, 9999, sendPackets: false);
        await Assert.That(character.Achievements.IsComplete(1681)).IsFalse();

        manager.ReportActability(character, 1, 10000, sendPackets: false);
        await Assert.That(character.Achievements.IsComplete(1681)).IsTrue();
    }

    [Test]
    public async Task ReportHeirLevel_CompletesTheFirstAncestralLevel()
    {
        using var scope = new AchievementDataScope(GuideRows);
        var character = new CharacterMock { Id = 9, Name = "Tester" };

        AchievementManager.Instance.ReportHeirLevel(character, sendPackets: false);
        await Assert.That(character.Achievements.IsComplete(3668)).IsFalse();

        character.HeirLevel = 1;
        AchievementManager.Instance.ReportHeirLevel(character, sendPackets: false);
        await Assert.That(character.Achievements.IsComplete(3668)).IsTrue();
    }

    [Test]
    public async Task ReportItemAcquired_WithoutAGradeInTheGoal_CountsEveryGrade()
    {
        using var scope = new AchievementDataScope(GuideRows);
        var character = new CharacterMock { Id = 10, Name = "Tester" };

        AchievementManager.Instance.ReportItemAcquired(character, 8001114, 2, 1);

        await Assert.That(character.Achievements.IsComplete(9000041)).IsTrue();
    }

    [Test]
    [Arguments(6, 7, false)]
    [Arguments(7, 8, true)]
    [Arguments(7, 9, true)]
    [Arguments(8, 9, false)]
    public async Task ReportItemGradeRaised_CountsWhenTheGoalsGradeIsReached(int before, int after, bool isComplete)
    {
        using var scope = new AchievementDataScope(GuideRows);
        var character = new CharacterMock { Id = 11, Name = "Tester" };

        AchievementManager.Instance.ReportItemGradeRaised(character, 38679, before, after, sendPackets: false);

        await Assert.That(character.Achievements.IsComplete(2702)).IsEqualTo(isComplete);
    }

    private static readonly string[] GuideRows =
    [
        "INSERT INTO achievements (id, complete_num, complete_or, is_active, is_hidden, item_num, item_id, name, or_unit_reqs) VALUES " +
            "(1681, 10000, 0, 1, 0, 1, 0, 'vocation', 0), (3668, 1, 0, 1, 0, 1, 0, 'ancestral', 0), " +
            "(9000041, 1, 1, 1, 0, 1, 0, 'coin', 0), (2702, 1, 0, 1, 0, 1, 0, 'cloak', 0)",
        "INSERT INTO achievement_objectives (id, achievement_id, or_unit_reqs, record_id) VALUES " +
            "(1, 1681, 0, 9001), (2, 3668, 0, 9002), (3, 9000041, 0, 9003), (4, 2702, 0, 9004)",
        "INSERT INTO char_records (id, kind_id, value1, value2) VALUES " +
            "(9001, 18, 1, 0), (9002, 78, 0, 0), (9003, 29, 8001114, 0), (9004, 29, 38679, 8)"
    ];

    private static readonly string[] SwitchedOffRows =
    [
        "INSERT INTO achievements (id, complete_num, complete_or, is_active, is_hidden, item_num, item_id, name, or_unit_reqs) VALUES " +
            "(2197, 5, 0, 0, 0, 1, 36007, 'switched off', 0), (170, 0, 1, 1, 0, 1, 0, 'parent', 0), (3637, 3, 0, 1, 0, 1, 0, 'next year', 0)",
        "INSERT INTO achievement_objectives (id, achievement_id, or_unit_reqs, record_id) VALUES " +
            "(4959, 2197, 0, 3981), (1, 170, 0, 9001), (2, 170, 0, 9002), (3, 3637, 0, 2867)",
        "INSERT INTO pre_completed_achievements (id, completed_achievement_id, my_achievement_id) VALUES (334, 2197, 3637)",
        "INSERT INTO char_records (id, kind_id, value1, value2) VALUES (3981, 41, 12823, 0), (9001, 9, 1651, 0), (9002, 9, 2197, 0)"
    ];

    /// <summary>Loads only the 3.5 rows this class needs and restores the singleton afterwards.</summary>
    private sealed class AchievementDataScope : IDisposable
    {
        private static readonly FieldInfo InstanceField = typeof(Singleton<AchievementGameData>).GetField(
            "s_instance", BindingFlags.Static | BindingFlags.NonPublic)!;

        private readonly object? _previous;
        private readonly SqliteConnection _db;

        public AchievementDataScope(params string[] moreRows)
        {
            _db = new SqliteConnection("Data Source=:memory:");
            _db.Open();

            Execute("CREATE TABLE achievements (id INTEGER PRIMARY KEY, category_id INTEGER, " +
                "sub_category_id INTEGER, complete_num INTEGER, complete_or INTEGER, description TEXT, " +
                "icon_id INTEGER, is_active INTEGER, is_hidden INTEGER, item_num INTEGER, item_id INTEGER, " +
                "name TEXT, or_unit_reqs INTEGER, parent_achievement_id INTEGER, priority INTEGER, summary TEXT)");
            Execute("CREATE TABLE achievement_objectives (id INTEGER PRIMARY KEY, achievement_id INTEGER, " +
                "or_unit_reqs INTEGER, record_id INTEGER)");
            Execute("CREATE TABLE pre_completed_achievements (id INTEGER PRIMARY KEY, " +
                "completed_achievement_id INTEGER, my_achievement_id INTEGER)");
            Execute("CREATE TABLE char_records (id INTEGER PRIMARY KEY, kind_id INTEGER, " +
                "value1 INTEGER, value2 INTEGER)");

            Execute("INSERT INTO achievements (id, category_id, sub_category_id, complete_num, complete_or, " +
                "description, icon_id, is_active, is_hidden, item_num, item_id, name, or_unit_reqs, " +
                "parent_achievement_id, priority, summary) VALUES " +
                "(1651, 2, 1, 3, 0, '', 0, 1, 0, 1, 0, 'first tier', 0, 1650, 0, ''), " +
                "(1652, 2, 1, 10, 0, '', 0, 1, 0, 1, 0, 'second tier', 0, 1650, 0, '')");
            Execute("INSERT INTO achievement_objectives (id, achievement_id, or_unit_reqs, record_id) VALUES " +
                "(3055, 1651, 0, 2867), (3056, 1652, 0, 2867)");
            Execute("INSERT INTO pre_completed_achievements " +
                "(id, completed_achievement_id, my_achievement_id) VALUES (333, 1651, 1652)");
            Execute("INSERT INTO char_records (id, kind_id, value1, value2) VALUES (2867, 45, 0, 0)");

            foreach (var rows in moreRows)
                Execute(rows);

            var data = new AchievementGameData();
            data.Load(_db, _db);
            data.PostLoad();

            _previous = InstanceField.GetValue(null);
            InstanceField.SetValue(null, data);
        }

        public void Dispose()
        {
            InstanceField.SetValue(null, _previous);
            _db.Dispose();
        }

        private void Execute(string sql)
        {
            using var command = _db.CreateCommand();
            command.CommandText = sql;
            command.ExecuteNonQuery();
        }
    }
}
