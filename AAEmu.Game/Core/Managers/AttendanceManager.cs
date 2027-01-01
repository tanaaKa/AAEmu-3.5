using AAEmu.Commons.Utils;
using AAEmu.Commons.Utils.DB;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Items.Actions;
using AAEmu.Game.Models.Game.Mails;

using MySql.Data.MySqlClient;

using NLog;

namespace AAEmu.Game.Core.Managers;

/// <summary>
/// Account-wide monthly attendance. The 3.5 client receives 31 i64 Unix timestamps in
/// <c>SCAccountAttendance</c> and one acknowledgement timestamp in <c>SCDbAttendanceTime</c>.
/// </summary>
public class AttendanceManager : Singleton<AttendanceManager>
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

    private readonly Lock _lock = new();

    public long[] LoadMonth(ulong accountId, DateTime utcNow)
    {
        try
        {
            using var connection = MySQL.CreateConnection();
            return AttendanceRules.ToSlots(ReadLogins(connection, accountId, AttendanceRules.CalendarDay(utcNow)));
        }
        catch (Exception exception)
        {
            // A database without the update keeps the calendar empty for this run.
            Logger.Error(exception, "Attendance: failed to load account {0}", accountId);
            return AttendanceRules.EmptyMonth();
        }
    }

    /// <summary>
    /// Counts the login of today once per account and hands out its reward
    /// </summary>
    public void Track(Character character, DateTime utcNow)
    {
        var attendedAt = new DateTimeOffset(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc)).ToUnixTimeSeconds();
        var isNew = false;
        try
        {
            using var connection = MySQL.CreateConnection();
            isNew = TryInsertLogin(connection, character.AccountId, AttendanceRules.CalendarDay(utcNow), attendedAt);
        }
        catch (Exception exception)
        {
            Logger.Error(exception, "Attendance: failed to mark account {0}", character.AccountId);
        }

        // The calendar comes last because the client builds its window from it again
        character.SendPacket(new SCDbAttendanceTimePacket(isNew, attendedAt));
        SendCalendar(character, utcNow);
        PayRewards(character, utcNow);
    }

    public void OnEnterWorld(Character character, DateTime utcNow)
    {
        SendCalendar(character, utcNow);
        PayRewards(character, utcNow);
    }

    /// <summary>
    /// Sends the calendar. The client only looks for a new day when it gets one, so players who stay online need it after midnight.
    /// </summary>
    public void SendCalendar(Character character, DateTime utcNow)
    {
        if (character == null || BotManager.IsBot(character))
            return;

        character.SendPacket(new SCAccountAttendancePacket(LoadMonth(character.AccountId, utcNow)));
    }

    /// <summary>
    /// Hands out the rewards for all logins of this month that were not paid yet
    /// </summary>
    public void PayRewards(Character character, DateTime utcNow)
    {
        if (character == null || BotManager.IsBot(character))
            return;

        var today = AttendanceRules.CalendarDay(utcNow);
        try
        {
            lock (_lock)
            {
                using var connection = MySQL.CreateConnection();
                foreach (var (day, number) in AttendanceRules.Unpaid(ReadLogins(connection, character.AccountId, today)))
                {
                    // The row is marked first, so a reward can never be handed out twice
                    if (!TrySetRewarded(connection, character.AccountId, today, day, true))
                        continue;

                    var rewards = AttendanceGameData.Instance.GetRewards(today.Year, today.Month, number);
                    var paid = rewards.Count(reward => Pay(character, reward, today.Month, number));
                    if (paid == 0 && rewards.Count > 0)
                        TrySetRewarded(connection, character.AccountId, today, day, false);
                    Logger.Info("Attendance: {0} ({1}) got {2} of {3} rewards for login {4} of month {5}",
                        character.Name, character.Id, paid, rewards.Count, number, today.Month);
                }
            }
        }
        catch (Exception exception)
        {
            Logger.Error(exception, "Attendance: failed to reward account {0}", character.AccountId);
        }
    }

    private static bool Pay(Character character, AttendanceReward reward, int month, int number)
    {
        var bag = character.Inventory.Bag;
        if (bag.SpaceLeftForItem(reward.ItemId) >= reward.ItemCount &&
            bag.AcquireDefaultItem(ItemTaskType.SkillEffectGainItem, reward.ItemId, reward.ItemCount))
            return true;

        var name = LocalizationManager.Instance.Get("items", "name", reward.ItemId, ItemManager.Instance.GetTemplate(reward.ItemId)?.Name ?? "");
        var mail = new BaseMail
        {
            MailType = MailType.Promotion,
            Title = AttendanceRules.RewardMailTitle(month, number),
            ReceiverName = character.Name
        };
        mail.Header.SenderName = AttendanceRules.RewardMailSender;
        mail.Header.ReceiverId = character.Id;
        mail.Body.Text = $"body('{BaseMail.EscapeLuaString(name)}')";
        mail.Body.SendDate = DateTime.UtcNow;
        mail.Body.RecvDate = DateTime.UtcNow;
        if (mail.SendWithItem(character.Inventory.MailAttachments, reward.ItemId, reward.ItemCount))
            return true;

        Logger.Error("Attendance: reward {0} x{1} could not be sent to {2} ({3})", reward.ItemId, reward.ItemCount, character.Name, character.Id);
        return false;
    }

    internal static List<AttendanceLogin> ReadLogins(MySqlConnection connection, ulong accountId, DateTime day)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT `day`, `attended_at`, `rewarded` FROM `account_attendance`
            WHERE `account_id` = @account AND `year` = @year AND `month` = @month AND `attended_at` <> 0
            """;
        AddMonth(command, accountId, day);
        using var reader = command.ExecuteReader();
        var logins = new List<AttendanceLogin>();
        while (reader.Read())
            logins.Add(new AttendanceLogin(reader.GetInt32("day"), reader.GetInt64("attended_at"), reader.GetBoolean("rewarded")));
        return logins;
    }

    /// <returns>False when this day was counted before</returns>
    internal static bool TryInsertLogin(MySqlConnection connection, ulong accountId, DateTime day, long attendedAt)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT IGNORE INTO `account_attendance` (`account_id`, `year`, `month`, `day`, `attended_at`)
            VALUES (@account, @year, @month, @day, @attendedAt)
            """;
        AddMonth(command, accountId, day);
        command.Parameters.AddWithValue("@day", day.Day);
        command.Parameters.AddWithValue("@attendedAt", attendedAt);
        return command.ExecuteNonQuery() == 1;
    }

    /// <returns>False when the row was already like this</returns>
    internal static bool TrySetRewarded(MySqlConnection connection, ulong accountId, DateTime month, int day, bool rewarded)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE `account_attendance` SET `rewarded` = @rewarded
            WHERE `account_id` = @account AND `year` = @year AND `month` = @month AND `day` = @day AND `rewarded` <> @rewarded
            """;
        AddMonth(command, accountId, month);
        command.Parameters.AddWithValue("@day", day);
        command.Parameters.AddWithValue("@rewarded", rewarded ? 1 : 0);
        return command.ExecuteNonQuery() == 1;
    }

    private static void AddMonth(MySqlCommand command, ulong accountId, DateTime day)
    {
        command.Parameters.AddWithValue("@account", accountId);
        command.Parameters.AddWithValue("@year", day.Year);
        command.Parameters.AddWithValue("@month", day.Month);
    }
}
