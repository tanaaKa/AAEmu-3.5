using System.Collections.Concurrent;

using AAEmu.Commons.Utils.DB;
using AAEmu.Game.Models.Game.InstantGame;

using MySql.Data.MySqlClient;

namespace AAEmu.Game.Models.Game.Char;

public partial class Character
{
    private readonly ConcurrentDictionary<uint, int> _arenaRatings = [];

    /// <summary>
    /// The rating in one arena, for a newcomer the value everybody starts with
    /// </summary>
    internal int GetArenaRating(uint battlefieldId) =>
        _arenaRatings.GetValueOrDefault(battlefieldId, ArenaRatingRules.DefaultRating);

    /// <summary>
    /// Changes the rating in one arena and stores it in the background
    /// </summary>
    internal void ChangeArenaRating(uint battlefieldId, int change)
    {
        if (change == 0)
            return;

        var rating = Math.Max(0, GetArenaRating(battlefieldId) + change);
        _arenaRatings[battlefieldId] = rating;
        _ = Task.Run(() => StoreArenaRating(battlefieldId, rating));
    }

    private void LoadArenaRatings(MySqlConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT battlefield_id, rating FROM character_arena_ratings WHERE character_id = @character";
        command.Parameters.AddWithValue("@character", Id);
        using var reader = command.ExecuteReader();
        _arenaRatings.Clear();
        while (reader.Read())
            _arenaRatings[reader.GetUInt32(0)] = reader.GetInt32(1);
    }

    private void StoreArenaRating(uint battlefieldId, int rating)
    {
        try
        {
            using var connection = MySQL.CreateConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO character_arena_ratings (character_id, battlefield_id, rating)
                VALUES (@character, @field, @rating)
                ON DUPLICATE KEY UPDATE rating = @rating
                """;
            command.Parameters.AddWithValue("@character", Id);
            command.Parameters.AddWithValue("@field", battlefieldId);
            command.Parameters.AddWithValue("@rating", rating);
            command.ExecuteNonQuery();
        }
        catch (Exception exception)
        {
            Logger.Error(exception, "Cannot store the rating {0} in battlefield {1} for character {2}", rating, battlefieldId, Id);
        }
    }
}
