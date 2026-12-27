using System.Text;
using MySql.Data.MySqlClient;

namespace AAEmu.Commons.Utils.DB;

/// <summary>
/// Writes many rows of a table with one command. A command for every single row made the save of a full server take seconds.
/// </summary>
public static class MySqlRows
{
    public const int RowsPerCommand = 200;

    /// <summary>
    /// Writes the rows within the transaction, without any rows nothing is sent
    /// </summary>
    /// <param name="connection">Connection to use</param>
    /// <param name="transaction">Transaction the rows belong to</param>
    /// <param name="insert">The command up to the values, like "REPLACE INTO friends(`id`,`owner`)"</param>
    /// <param name="rows">The values of each row in the order of the columns</param>
    /// <param name="suffix">What follows the values, like "ON DUPLICATE KEY UPDATE"</param>
    public static void Write(MySqlConnection connection, MySqlTransaction transaction, string insert, IEnumerable<object[]> rows, string suffix = "")
    {
        if (MySqlBatch.Current is { } batch)
        {
            batch.Add(insert, rows, suffix);
            return;
        }

        foreach (var part in rows.Chunk(RowsPerCommand))
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = CommandText(insert, part, suffix);

            var number = 0;
            foreach (var value in part.SelectMany(row => row))
                command.Parameters.AddWithValue($"@v{number++}", value);
            command.ExecuteNonQuery();
        }
    }

    /// <summary>
    /// Writes the rows of a part of an owner, unless a gathered save finds them the way it left them.
    /// Only for tables no one else writes while the owner is in the game.
    /// </summary>
    /// <param name="connection">Connection to use</param>
    /// <param name="transaction">Transaction the rows belong to</param>
    /// <param name="insert">The command up to the values</param>
    /// <param name="rows">All rows of the owner</param>
    /// <param name="suffix">What follows the values</param>
    /// <param name="force">True when rows of the part were deleted since the last save</param>
    public static void WriteChanged(MySqlConnection connection, MySqlTransaction transaction, string insert, IEnumerable<object[]> rows, string suffix = "", bool force = false)
    {
        var all = rows.ToArray();
        if (MySqlBatch.Current?.IsSaved(insert, all, force) != true)
            Write(connection, transaction, insert, all, suffix);
    }

    /// <summary>
    /// Replaces all rows of an owner by the given ones, unless a gathered save finds them the way it left them
    /// </summary>
    /// <param name="connection">Connection to use</param>
    /// <param name="transaction">Transaction the rows belong to</param>
    /// <param name="delete">The command up to the owners, like "DELETE FROM friends WHERE `owner`"</param>
    /// <param name="owner">Whose rows are replaced</param>
    /// <param name="insert">The command up to the values</param>
    /// <param name="rows">All rows of the owner</param>
    public static void Rewrite(MySqlConnection connection, MySqlTransaction transaction, string delete, object owner, string insert, IEnumerable<object[]> rows)
    {
        var all = rows.ToArray();
        if (MySqlBatch.Current is { } batch)
        {
            if (!batch.IsSaved(insert, all))
                batch.AddRewrite(delete, owner, insert, all);
            return;
        }

        Delete(connection, transaction, delete, [owner]);
        Write(connection, transaction, insert, all);
    }

    /// <summary>
    /// Deletes single rows, while a batch gathers they go together with those of all other owners and before any row is written
    /// </summary>
    /// <param name="connection">Connection to use</param>
    /// <param name="transaction">Transaction the rows belong to</param>
    /// <param name="delete">The command up to the keys, like "DELETE FROM friends WHERE (`owner`,`friend_id`)"</param>
    /// <param name="keys">The values that name each row in the order of the columns</param>
    public static void DeleteRows(MySqlConnection connection, MySqlTransaction transaction, string delete, IEnumerable<object[]> keys)
    {
        if (MySqlBatch.Current is { } batch)
        {
            batch.AddDelete(delete, keys);
            return;
        }

        foreach (var part in keys.Chunk(RowsPerCommand))
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = DeleteText(delete, part);

            var number = 0;
            foreach (var value in part.SelectMany(key => key))
                command.Parameters.AddWithValue($"@v{number++}", value);
            command.ExecuteNonQuery();
        }
    }

    /// <summary>
    /// The command that deletes some rows, with a numbered parameter for each value of their keys
    /// </summary>
    public static string DeleteText(string delete, IReadOnlyList<object[]> keys)
    {
        var number = 0;
        return $"{delete} IN ({string.Join(",", keys.Select(key => $"({string.Join(",", key.Select(_ => $"@v{number++}"))})"))})";
    }

    internal static void Delete(MySqlConnection connection, MySqlTransaction transaction, string delete, IReadOnlyList<object> owners)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"{delete} IN ({string.Join(",", owners.Select((_, number) => $"@v{number}"))})";
        for (var number = 0; number < owners.Count; number++)
            command.Parameters.AddWithValue($"@v{number}", owners[number]);
        command.ExecuteNonQuery();
    }

    /// <summary>
    /// The command for some rows, with a numbered parameter for each value
    /// </summary>
    public static string CommandText(string insert, IReadOnlyList<object[]> rows, string suffix = "")
    {
        var text = new StringBuilder(insert).Append(" VALUES ");
        var number = 0;
        for (var i = 0; i < rows.Count; i++)
        {
            text.Append(i == 0 ? "(" : ",(");
            for (var column = 0; column < rows[i].Length; column++)
                text.Append(column == 0 ? "@v" : ",@v").Append(number++);
            text.Append(')');
        }

        return suffix.Length == 0 ? text.ToString() : text.Append(' ').Append(suffix).ToString();
    }
}
