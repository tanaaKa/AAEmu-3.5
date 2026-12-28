namespace AAEmu.Game.Models.Game.Bots;

/// <summary>
/// When there is much talk and when there is little: quiet at night and in the morning, busy in the evening and for a
/// few minutes after something big happened. Conversations come in clusters with pauses between them.
/// </summary>
public static class BotChatRhythm
{
    private static readonly TimeSpan s_excitement = TimeSpan.FromMinutes(4);

    /// <summary>With one event after the other nobody would ever calm down</summary>
    private static readonly TimeSpan s_calm = TimeSpan.FromMinutes(12);
    private static long s_excitedUntil;

    /// <summary>
    /// By how much the time between two conversations grows or shrinks at an hour of the day
    /// </summary>
    /// <param name="local">The time where the server stands</param>
    public static double HourFactor(DateTime local)
    {
        var factor = local.Hour switch
        {
            < 2 => 1.3,
            < 7 => 2.0,
            < 11 => 1.5,
            < 16 => 1.1,
            < 18 => 0.9,
            < 23 => 0.65,
            _ => 0.9
        };

        return local.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? factor * 0.85 : factor;
    }

    /// <summary>Something big happened, everybody talks for a while</summary>
    public static void Excite(DateTime now)
    {
        var until = Interlocked.Read(ref s_excitedUntil);
        if (now.Ticks > until + s_calm.Ticks)
            Interlocked.CompareExchange(ref s_excitedUntil, (now + s_excitement).Ticks, until);
    }

    public static bool IsExcited(DateTime now) => now.Ticks < Interlocked.Read(ref s_excitedUntil);

    /// <summary>
    /// The time until the next conversation. One in four follows soon on the last one.
    /// </summary>
    public static TimeSpan Next(double averageSeconds, double factor, Random random)
    {
        var share = random.Next(4) == 0 ? 0.12 + random.NextDouble() * 0.25 : 0.6 + random.NextDouble() * 1.3;
        return TimeSpan.FromSeconds(Math.Max(5, averageSeconds * factor * share));
    }

    /// <summary>
    /// The factor for this moment
    /// </summary>
    /// <param name="byHour">False when every hour of the day is the same</param>
    public static double Factor(DateTime now, DateTime local, bool byHour) => (byHour ? HourFactor(local) : 1) * (IsExcited(now) ? 0.5 : 1);
}
