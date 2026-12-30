using System.Collections.Concurrent;

using AAEmu.Commons.Utils;
using AAEmu.Commons.Utils.DB;
using AAEmu.Game.Models;
using AAEmu.Game.Models.Game.Char;

using NLog;

namespace AAEmu.Game.Core.Managers;

public enum RejoinKind : byte
{
    Guild = 0,
    Family = 1
}

/// <summary>
/// Who left a guild or family a short time ago and has to wait before joining the next one
/// </summary>
public class RejoinWaits : Singleton<RejoinWaits>
{
    private static Logger Logger { get; } = LogManager.GetCurrentClassLogger();
    private readonly ConcurrentDictionary<(uint CharacterId, RejoinKind Kind), DateTime> _until = [];

    /// <summary>Tests replace this to do without a database</summary>
    internal Action<uint, RejoinKind, DateTime> Store { get; set; } = StoreInDatabase;

    public void Load()
    {
        _until.Clear();
        using var connection = MySQL.CreateConnection();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "DELETE FROM group_rejoin_waits WHERE `until` < @now";
            command.Parameters.AddWithValue("@now", DateTime.UtcNow);
            command.ExecuteNonQuery();
        }

        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT `character_id`, `kind`, `until` FROM group_rejoin_waits";
            using var reader = command.ExecuteReader();
            while (reader.Read())
                _until[(reader.GetUInt32("character_id"), (RejoinKind)reader.GetByte("kind"))] = reader.GetDateTime("until");
        }
    }

    public void Start(uint characterId, RejoinKind kind)
    {
        var features = AppConfiguration.Instance.ExtraFeatures;
        var hours = kind == RejoinKind.Guild ? features.GuildRejoinHours : features.FamilyRejoinHours;
        if (hours <= 0)
            return;

        var until = DateTime.UtcNow.AddHours(hours);
        _until[(characterId, kind)] = until;
        Try(() => Store(characterId, kind, until));
    }

    public void Clear(uint characterId)
    {
        foreach (var kind in Enum.GetValues<RejoinKind>())
            if (_until.TryRemove((characterId, kind), out _))
                Try(() => Store(characterId, kind, DateTime.UnixEpoch));
    }

    /// <returns>Zero when the character may join again</returns>
    public TimeSpan GetRemaining(uint characterId, RejoinKind kind, DateTime now) =>
        _until.TryGetValue((characterId, kind), out var until) && until > now ? until - now : TimeSpan.Zero;

    /// <summary>
    /// Whether the character has to wait. The one who tried it is told so.
    /// </summary>
    public bool Holds(Character character, RejoinKind kind, Character informed)
    {
        if (character == null || BotManager.IsBot(character) || GetRemaining(character.Id, kind, DateTime.UtcNow) is not { Ticks: > 0 } remaining)
            return false;

        var time = remaining.TotalHours >= 1 ? $"{Math.Ceiling(remaining.TotalHours)} hour(s)" : $"{Math.Ceiling(remaining.TotalMinutes)} minute(s)";
        informed?.SendMessage($"{(ReferenceEquals(character, informed) ? "You" : character.Name)} cannot join a {(kind == RejoinKind.Guild ? "guild" : "family")} for another {time}.");
        return true;
    }

    private static void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception e)
        {
            Logger.Error(e, "A waiting time for guilds and families could not be saved");
        }
    }

    private static void StoreInDatabase(uint characterId, RejoinKind kind, DateTime until)
    {
        using var connection = MySQL.CreateConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "REPLACE INTO group_rejoin_waits(`character_id`, `kind`, `until`) VALUES (@character_id, @kind, @until)";
        command.Parameters.AddWithValue("@character_id", characterId);
        command.Parameters.AddWithValue("@kind", (byte)kind);
        command.Parameters.AddWithValue("@until", until);
        command.ExecuteNonQuery();
    }
}
