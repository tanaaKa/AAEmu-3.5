using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Connections;

namespace AAEmu.Game.Models;

#pragma warning disable IDE0052 // Remove unread private members

public class AccountPayment(GameConnection connection)
{
    private GameConnection _connection = connection;

    public PaymentMethodType Method { get; set; } = PaymentMethodType.Premium;
    public int Location { get; set; } = 1;

    public DateTime StartTime { get; set; } = new(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    public DateTime EndTime { get; set; } = new(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// Checks if Premium is currently active
    /// </summary>
    public bool PremiumState
    {
        get => Method == PaymentMethodType.Premium && DateTime.UtcNow >= StartTime && DateTime.UtcNow <= EndTime &&
               IsPatronAccount(_connection.AccountId);
    }

    /// <summary>
    /// Paid time left in seconds, the client is told this next to the end date
    /// </summary>
    public long RemainingSeconds => PremiumState ? (long)(EndTime - DateTime.UtcNow).TotalSeconds : 0;

    /// <summary>
    /// Every player account has Patron status, bot accounts never do. Also works for accounts that are offline.
    /// </summary>
    public static bool IsPatronAccount(ulong accountId) => !BotManager.IsBotAccount(accountId);
}

/// <summary>
/// Registered payment type.
/// Scripts seem to reference the following types related to labor info: person, person_time, pcbang, trial, event (siege_event)
/// </summary>
public enum PaymentMethodType
{
    Premium = 1,
    Demo = 3,
    None = 5
}
