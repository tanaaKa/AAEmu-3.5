using System.Globalization;

namespace AAEmu.Game.Models.Game;

/// <param name="Day">Day of the month</param>
/// <param name="AttendedAt">Unix time of the login</param>
/// <param name="Rewarded">Whether the reward was handed out</param>
public readonly record struct AttendanceLogin(int Day, long AttendedAt, bool Rewarded);

/// <param name="ItemId">The reward</param>
/// <param name="ItemCount">How many of it</param>
public readonly record struct AttendanceReward(uint ItemId, int ItemCount);

/// <summary>Account-wide attendance calendar rules: one slot per day of the current month.</summary>
public static class AttendanceRules
{
    public const int DaysInMonth = 31;

    /// <summary>Sender of the reward letter. The client has the texts of this letter itself.</summary>
    public const string RewardMailSender = ".accountAttendance";

    /// <summary>
    /// A few seconds after the midnight that the client shows, so its clock has passed it too
    /// </summary>
    public static string NewDayCron => $"5 {ClientClock.MinutesBehindUtc % 60} {ClientClock.MinutesBehindUtc / 60} */1 * *";

    public static long[] EmptyMonth() => new long[DaysInMonth];

    /// <summary>The day that a login counts for. It begins at the midnight that the client shows.</summary>
    public static DateTime CalendarDay(DateTime utcNow) => ClientClock.FromUtc(utcNow).Date;

    public static long[] ToSlots(IEnumerable<AttendanceLogin> logins)
    {
        var slots = EmptyMonth();
        foreach (var login in logins)
            if (login.Day is >= 1 and <= DaysInMonth)
                slots[login.Day - 1] = login.AttendedAt;
        return slots;
    }

    /// <summary>
    /// The logins of a month whose rewards are still owed. The reward depends on the number of the login and not on the date.
    /// </summary>
    public static List<(int Day, int Number)> Unpaid(IEnumerable<AttendanceLogin> logins) =>
        logins.OrderBy(login => login.Day).Select((login, index) => (login, Number: index + 1))
            .Where(entry => !entry.login.Rewarded).Select(entry => (entry.login.Day, entry.Number)).ToList();

    public static string RewardMailTitle(int month, int number) =>
        $"title('{number}', '{CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(month)}')";
}
