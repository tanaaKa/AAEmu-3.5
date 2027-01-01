using AAEmu.Game.Core.Managers;
using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game;

using Microsoft.Data.Sqlite;

using NCrontab;

namespace AAEmu.UnitTests.Game.Models.Game;

public class AttendanceRulesTests
{
    [Test]
    public async Task ToSlots_TwoLogins_FillsTheSlotsOfTheirDays()
    {
        var slots = AttendanceRules.ToSlots([new AttendanceLogin(1, 100, true), new AttendanceLogin(31, 200, false), new AttendanceLogin(32, 300, false)]);

        await Assert.That(slots.Length).IsEqualTo(AttendanceRules.DaysInMonth);
        await Assert.That((slots[0], slots[30])).IsEqualTo((100L, 200L));
        await Assert.That(slots.Count(value => value != 0)).IsEqualTo(2);
    }

    [Test]
    [Arguments("2026-12-29T21:30:00", "2026-12-29")]
    [Arguments("2026-12-30T04:59:59", "2026-12-29")]
    [Arguments("2026-12-30T05:00:00", "2026-12-30")]
    [Arguments("2027-01-01T01:00:00", "2026-12-31")]
    public async Task CalendarDay_BeginsAtTheMidnightThatTheClientShows(string utcNow, string expected)
    {
        await Assert.That(AttendanceRules.CalendarDay(DateTime.Parse(utcNow))).IsEqualTo(DateTime.Parse(expected));
    }

    [Test]
    public async Task NewDayCron_RunsRightAfterTheDayOfTheCalendarChanges()
    {
        var evening = new DateTime(2026, 12, 31, 20, 0, 0, DateTimeKind.Utc);

        var next = CrontabSchedule.Parse(AttendanceRules.NewDayCron, TaskManager.s_crontabScheduleParseOptions).GetNextOccurrence(evening);

        await Assert.That(next).IsEqualTo(new DateTime(2027, 1, 1, 5, 0, 5));
        await Assert.That(AttendanceRules.CalendarDay(next)).IsEqualTo(new DateTime(2027, 1, 1));
        await Assert.That(AttendanceRules.CalendarDay(next.AddSeconds(-10))).IsEqualTo(new DateTime(2026, 12, 31));
    }

    [Test]
    public async Task Unpaid_CountsTheLoginsAndNotTheDates()
    {
        var unpaid = AttendanceRules.Unpaid([new AttendanceLogin(29, 3, false), new AttendanceLogin(3, 1, true), new AttendanceLogin(28, 2, false)]);

        await Assert.That(unpaid).IsEquivalentTo([(28, 2), (29, 3)]);
    }

    [Test]
    public async Task RewardMailTitle_NamesTheNumberAndTheMonth()
    {
        await Assert.That(AttendanceRules.RewardMailTitle(12, 3)).IsEqualTo("title('3', 'December')");
    }

    [Test]
    public async Task GetRewards_FindsDailyAndBonusRewardAndFallsBackToTheLastKnownYear()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE account_attendance_rewards (id INT, additional_reward NUM, day_count INT, item_count INT, item_grade_id INT, item_id INT, month INT, year INT);
            INSERT INTO account_attendance_rewards VALUES (1, 1, 7, 50, 0, 29730, 12, 2026), (2, 0, 7, 1, 0, 29912, 12, 2026), (3, 0, 7, 9, 0, 500, 12, 2025), (4, 0, 8, 7, 0, 34819, 12, 2026);
            """;
        await command.ExecuteNonQueryAsync();
        var data = new AttendanceGameData();
        data.Load(connection, null);

        await Assert.That(data.GetRewards(2026, 12, 7).Select(reward => (reward.ItemId, reward.ItemCount))).IsEquivalentTo([(29912u, 1), (29730u, 50)]);
        await Assert.That(data.GetRewards(2027, 12, 8).Single().ItemId).IsEqualTo(34819u);
        await Assert.That(data.GetRewards(2026, 12, 26).Count).IsEqualTo(0);
        await Assert.That(data.GetRewards(2027, 1, 1).Count).IsEqualTo(0);
    }
}
