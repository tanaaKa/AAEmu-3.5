namespace AAEmu.Game.Models.Game;

/// <summary>
/// The time that the client shows as the time of the server. The server itself counts in UTC.
/// </summary>
public static class ClientClock
{
    /// <summary>Sent to the client at login. Its windows count days with it.</summary>
    public const int MinutesBehindUtc = 300;

    public static DateTime FromUtc(DateTime utcNow) => utcNow.AddMinutes(-MinutesBehindUtc);
}
