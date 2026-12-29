using System.Collections.Concurrent;
using AAEmu.Commons.Utils;
using AAEmu.Commons.Utils.DB;
using AAEmu.Game.Core.Network.Connections;
using AAEmu.Game.Models;
using AAEmu.Game.Models.Account;

using NLog;

namespace AAEmu.Game.Core.Managers;

/// <summary>
/// Управляет соединениями и игровыми настройками аккаунта.
/// Метод <c>Load()</c> отсутствует; данные аккаунта хранятся в MySQL-таблице <c>accounts</c>, а не в <c>compact.sqlite3</c> / <c>compact.server.table.sqlite3</c>.
/// Поля таблицы accounts: account_id, access_level, labor, credits, loyalty, last_updated, last_login, last_labor_tick, last_credits_tick, last_loyalty_tick, divine_clock_time, divine_clock_taken.
/// </summary>
public partial class AccountManager(ITickManager tickManager, ITimedRewardsManager timedRewardsManager) : Singleton<AccountManager>, IAccountManager
{
    private static Logger Logger { get; } = LogManager.GetCurrentClassLogger();

    /// <summary>How often changed labor and divine clocks are written to the database</summary>
    private static readonly TimeSpan s_saveInterval = TimeSpan.FromSeconds(30);

    private readonly ConcurrentDictionary<ulong, GameConnection> _accounts = new();
    private readonly Dictionary<ulong, object> _locks = [];
    private readonly PendingAccountValues _pending = new();
    private readonly object _saveLock = new();

    public void Initialize()
    {
        var onTick = tickManager.OnTick;
        onTick.Subscribe(RemoveDeadConnections, TimeSpan.FromSeconds(30));
        onTick.Subscribe(_ => SaveChanges(), s_saveInterval, true);
    }

    /// <summary>
    /// Writes the labor and divine clocks that changed since the last time, all in one transaction
    /// </summary>
    public void SaveChanges()
    {
        lock (_saveLock)
        {
            var changes = _pending.TakeChanges();
            try
            {
                if (changes.Count > 0)
                    WriteChanges(changes);
                _pending.ForgetUnused(Contains);
            }
            catch (Exception e)
            {
                _pending.PutBack(changes);
                Logger.Error($"{e.Message}\n{e.StackTrace}");
            }
        }
    }

    private static void WriteChanges(List<AccountChange> changes)
    {
        using var connection = MySQL.CreateConnection();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "UPDATE accounts SET labor = COALESCE(@labor, labor), last_labor_tick = COALESCE(@last_labor_tick, last_labor_tick), " +
                              "divine_clock_time = COALESCE(@divine_clock_time, divine_clock_time), divine_clock_taken = COALESCE(@divine_clock_taken, divine_clock_taken) " +
                              "WHERE account_id = @account_id";
        foreach (var change in changes)
        {
            command.Parameters.Clear();
            command.Parameters.AddWithValue("@account_id", change.AccountId);
            command.Parameters.AddWithValue("@labor", change.Labor);
            command.Parameters.AddWithValue("@last_labor_tick", change.LastLaborTick);
            command.Parameters.AddWithValue("@divine_clock_time", change.DivineClockTime);
            command.Parameters.AddWithValue("@divine_clock_taken", change.DivineClockTaken);
            command.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    public void Add(GameConnection connection)
    {
        if (_accounts.ContainsKey(connection.AccountId))
            return;
        _accounts.TryAdd(connection.AccountId, connection);
        var lastLogin = UpdateLoginTime(connection.AccountId, DateTime.UtcNow);
        var accountDetails = GetAccountDetails(connection.AccountId);
        if (lastLogin < DateTime.UtcNow.Date)
        {
            // Logged in for a new day
            timedRewardsManager.DoDailyAccountLogin(connection.AccountId);
        }
        if (TimedRewardsManager.RestartsCreditWait(accountDetails.LastCreditsTick, DateTime.UtcNow, AppConfiguration.Instance.Credits, connection.Payment.PremiumState))
            UpdateTickTimes(connection.AccountId, DateTime.UtcNow, false, true, false);

        // Add offline labor
        timedRewardsManager.AddOfflineLabor(connection, lastLogin, accountDetails.Labor);
    }

    private void RemoveDeadConnections(TimeSpan delta)
    {
        foreach (var gameConnection in _accounts.Values.ToList().Where(gameConnection => gameConnection.LastPing + TimeSpan.FromSeconds(30) < DateTime.UtcNow))
        {
            var lastPing = gameConnection.LastPing;
            Logger.Warn(
                "[NET-DIAG] Ping timeout: session={SessionId}, account={AccountId}, character={CharacterId}, state={State}, lastPingUtc={LastPingUtc:O}, pingAgeSeconds={PingAgeSeconds:F3}, timeoutSeconds=30",
                gameConnection.Id, gameConnection.AccountId, gameConnection.ActiveChar?.Id, gameConnection.State,
                lastPing, lastPing == default ? -1 : (DateTime.UtcNow - lastPing).TotalSeconds);
            if (gameConnection.ActiveChar != null)
                Logger.Trace($"Disconnecting {gameConnection.ActiveChar.Name} due to no network activity");
            gameConnection.Shutdown();
        }
    }

    public void Remove(ulong id)
    {
        _accounts.TryRemove(id, out _);
    }

    public bool Contains(ulong id)
    {
        return _accounts.ContainsKey(id);
    }

    public int Count() => _accounts.Count;

    public AccountDetails GetAccountDetailsInternal(ulong accountId)
    {
        var res = new AccountDetails();
        try
        {
            using var connection = MySQL.CreateConnection();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT * FROM accounts WHERE account_id = @acc_id";
            command.Parameters.AddWithValue("@acc_id", accountId);
            command.Prepare();
            using var reader = command.ExecuteReader();
            if (reader.Read())
            {
                res.AccountId = reader.GetUInt64("account_id");
                res.AccessLevel = reader.GetInt32("access_level");
                res.Labor = reader.GetInt16("labor");
                res.Credits = reader.GetInt32("credits");
                res.Loyalty = reader.GetInt32("loyalty");
                res.LastUpdated = reader.GetDateTime("last_updated");
                res.LastLogin = reader.GetDateTime("last_login");
                res.LastLaborTick = reader.GetDateTime("last_labor_tick");
                res.LastCreditsTick = reader.GetDateTime("last_credits_tick");
                res.LastLoyaltyTick = reader.GetDateTime("last_loyalty_tick");
                _pending.ApplyTo(accountId, ref res);
                return res;
            }

            reader.Close();

            // Account didn't exist, check if it's our first
            command.CommandText = "SELECT COUNT(*) FROM accounts";
            command.Prepare();
            var accountCount = (int)(long)(command.ExecuteScalar() ?? 0L);
            var newAccessLevel = accountCount <= 0
                ? AppConfiguration.Instance.Account.AccessLevelFirstAccount
                : 0;

            command.CommandText = "INSERT INTO accounts (account_id, access_level, labor, credits, loyalty, last_login, last_labor_tick, last_credits_tick, last_loyalty_tick) VALUES (@acc_id, @access_level, @labor, @credits, @loyalty, @last_login, @last_labor_tick, @last_credits_tick, @last_loyalty_tick)";
            command.Parameters.AddWithValue("@access_level", newAccessLevel);
            command.Parameters.AddWithValue("@labor", AppConfiguration.Instance.Labor.Default);
            command.Parameters.AddWithValue("@credits", AppConfiguration.Instance.Credits.Default);
            command.Parameters.AddWithValue("@loyalty", AppConfiguration.Instance.Loyalty.Default);
            command.Parameters.AddWithValue("@last_login", DateTime.UtcNow);
            command.Parameters.AddWithValue("@last_labor_tick", DateTime.UtcNow);
            command.Parameters.AddWithValue("@last_credits_tick", DateTime.UtcNow);
            command.Parameters.AddWithValue("@last_loyalty_tick", DateTime.UtcNow);
            command.Prepare();
            command.ExecuteNonQuery();
            res.AccountId = (ulong)command.LastInsertedId;
            res.LastLogin = DateTime.UtcNow;
            res.LastUpdated = DateTime.UtcNow;
            res.LastLaborTick = DateTime.UtcNow;
            res.LastCreditsTick = DateTime.UtcNow;
            res.LastLoyaltyTick = DateTime.UtcNow;
            return res;
        }
        catch (Exception e)
        {
            Logger.Error(e.Message);
            return res;
        }

    }

    public AccountDetails GetAccountDetails(ulong accountId)
    {
        object accLock;
        lock (_locks)
        {
            if (!_locks.TryGetValue(accountId, out accLock))
            {
                accLock = new object();
                _locks.Add(accountId, accLock);
            }
        }
        lock (accLock)
        {
            try
            {
                return GetAccountDetailsInternal(accountId);
            }
            catch (Exception e)
            {
                Logger.Error(e.Message);
                return new AccountDetails();
            }
        }
    }

    public bool AddCredits(ulong accountId, int creditsAmount)
    {
        object accLock;
        lock (_locks)
        {
            if (!_locks.TryGetValue(accountId, out accLock))
            {
                accLock = new object();
                _locks.Add(accountId, accLock);
            }
        }
        lock (accLock)
        {
            try
            {
                using var connection = MySQL.CreateConnection();
                using var command = connection.CreateCommand();
                command.CommandText = "INSERT INTO accounts (account_id, credits) VALUES(@acc_id, @credits_amount) ON DUPLICATE KEY UPDATE credits = credits + @credits_amount";
                command.Parameters.AddWithValue("@acc_id", accountId);
                command.Parameters.AddWithValue("@credits_amount", creditsAmount);
                command.Prepare();
                return command.ExecuteNonQuery() > 0;
            }
            catch (Exception e)
            {
                Logger.Error($"{e.Message}\n{e.StackTrace}");
                return false;
            }
        }
    }

    public bool RemoveCredits(ulong accountId, int credits) => AddCredits(accountId, -credits);

    public bool AddLoyalty(ulong accountId, int loyaltyAmount)
    {
        object accLock;
        lock (_locks)
        {
            if (!_locks.TryGetValue(accountId, out accLock))
            {
                accLock = new object();
                _locks.Add(accountId, accLock);
            }
        }
        lock (accLock)
        {
            try
            {
                using var connection = MySQL.CreateConnection();
                using var command = connection.CreateCommand();
                command.CommandText = "INSERT INTO accounts (account_id, loyalty) VALUES(@acc_id, @loyalty_amount) ON DUPLICATE KEY UPDATE loyalty = loyalty + @loyalty_amount";
                command.Parameters.AddWithValue("@acc_id", accountId);
                command.Parameters.AddWithValue("@loyalty_amount", loyaltyAmount);
                command.Prepare();
                return command.ExecuteNonQuery() > 0;
            }
            catch (Exception e)
            {
                Logger.Error($"{e.Message}\n{e.StackTrace}");
                return false;
            }
        }
    }

    /// <summary>
    /// Sets the labor of an account, <see cref="SaveChanges"/> writes it to the database a little later
    /// </summary>
    /// <param name="accountId"></param>
    /// <param name="laborPower"></param>
    public void UpdateLabor(ulong accountId, short laborPower)
    {
        _pending.SetLabor(accountId, laborPower);
    }

    /// <summary>
    /// Updates the login time to a new time and returns the old time
    /// </summary>
    /// <param name="accountId"></param>
    /// <param name="newTime"></param>
    /// <returns>Previous value for LastLogin</returns>
    public DateTime UpdateLoginTime(ulong accountId, DateTime newTime)
    {
        object accLock;
        lock (_locks)
        {
            if (!_locks.TryGetValue(accountId, out accLock))
            {
                accLock = new object();
                _locks.Add(accountId, accLock);
            }
        }

        lock (accLock)
        {
            try
            {
                var res = GetAccountDetailsInternal(accountId);

                using var connection = MySQL.CreateConnection();
                using var command = connection.CreateCommand();
                command.CommandText = "UPDATE accounts SET last_login = @last_login WHERE account_id = @account_id";
                command.Parameters.AddWithValue("@account_id", accountId);
                command.Parameters.AddWithValue("@last_login", newTime);
                command.Prepare();
                command.ExecuteNonQuery();

                return res.LastLogin;
            }
            catch (Exception e)
            {
                Logger.Error($"{e.Message}\n{e.StackTrace}");
                return DateTime.UtcNow;
            }
        }
    }

    /// <summary>
    /// Updates tick timer in DB, do not set more than one flag at a time. The one for labor is written together with the labor.
    /// </summary>
    /// <param name="accountId"></param>
    /// <param name="newTime"></param>
    /// <param name="updateLabor"></param>
    /// <param name="updateCredits"></param>
    /// <param name="updateLoyalty"></param>
    public void UpdateTickTimes(ulong accountId, DateTime newTime, bool updateLabor, bool updateCredits, bool updateLoyalty)
    {
        if (updateLabor && !updateCredits && !updateLoyalty)
        {
            _pending.SetLastLaborTick(accountId, newTime);
            return;
        }

        object accLock;
        lock (_locks)
        {
            if (!_locks.TryGetValue(accountId, out accLock))
            {
                accLock = new object();
                _locks.Add(accountId, accLock);
            }
        }

        lock (accLock)
        {
            try
            {
                using var connection = MySQL.CreateConnection();
                using var command = connection.CreateCommand();
                var updateFieldName = "error";
                if (updateCredits)
                    updateFieldName = "last_credits_tick";
                if (updateLoyalty)
                    updateFieldName = "last_loyalty_tick";
                command.CommandText = $"UPDATE accounts SET {updateFieldName} = @new_time WHERE account_id = @account_id";
                command.Parameters.AddWithValue("@account_id", accountId);
                command.Parameters.AddWithValue("@new_time", newTime);
                command.Prepare();
                command.ExecuteNonQuery();
            }
            catch (Exception e)
            {
                Logger.Error($"{e.Message}\n{e.StackTrace}");
            }
        }
    }

    /// <summary>
    /// Updates the divine_clock_time and divine_clock_taken values for given account, <see cref="SaveChanges"/> writes them to the database a little later
    /// </summary>
    /// <param name="accountId"></param>
    /// <param name="timeElapsed"></param>
    /// <param name="timesTaken"></param>
    public void UpdateDivineClock(ulong accountId, uint timeElapsed, uint timesTaken)
    {
        _pending.SetDivineClock(accountId, timeElapsed, timesTaken);
    }

    /// <summary>
    /// Returns the divine_clock_time and divine_clock_taken values for given account
    /// </summary>
    /// <param name="accountId"></param>
    /// <returns></returns>
    public (uint, uint) GetDivineClock(ulong accountId)
    {
        if (_pending.DivineClock(accountId) is { } known)
            return known;

        var timeElapsed = 0u;
        var timesTaken = 0u;
        object accLock;
        lock (_locks)
        {
            if (!_locks.TryGetValue(accountId, out accLock))
            {
                accLock = new object();
                _locks.Add(accountId, accLock);
            }
        }
        lock (accLock)
        {
            try
            {
                using var connection = MySQL.CreateConnection();
                using var command = connection.CreateCommand();
                command.CommandText = "SELECT account_id, divine_clock_time, divine_clock_taken FROM accounts WHERE account_id = @account_id";
                command.Parameters.AddWithValue("@account_id", accountId);
                command.Prepare();
                using var reader = command.ExecuteReader();
                if (reader.Read())
                {
                    timeElapsed = reader.GetUInt32("divine_clock_time");
                    timesTaken = reader.GetUInt32("divine_clock_taken");
                    (timeElapsed, timesTaken) = _pending.RememberDivineClock(accountId, timeElapsed, timesTaken);
                }
                reader.Close();
            }
            catch (Exception e)
            {
                Logger.Error($"{e.Message}\n{e.StackTrace}");
            }
        }

        return (timeElapsed, timesTaken);
    }
}
