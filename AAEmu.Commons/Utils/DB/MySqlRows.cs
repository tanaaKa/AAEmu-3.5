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
