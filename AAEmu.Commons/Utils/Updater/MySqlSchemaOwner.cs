using MySql.Data.MySqlClient;

namespace AAEmu.Commons.Utils.Updater;

/// <summary>
/// Keeps this server out of databases that belong to another client version.
/// An ArcheAge 1.2 server can run next to this one on the same MySQL.
/// </summary>
internal static class MySqlSchemaOwner
{
    /// <summary>
    /// Journal entry that marks a database as one of this server's own.
    /// </summary>
    internal const string OwnerRecord = "aaemu/client-3.5";

    private const int UnknownTable = 1146;

    /// <summary>
    /// Stops the start before anything is written when another server set up the configured database.
    /// </summary>
    internal static void Check(MySqlConnection connection, string moduleName)
    {
        var journal = ReadScriptNames(connection);

        // The updater judges a database without a journal by its tables
        if (journal.Count == 0 || BelongsHere(moduleName, journal, HasSuccessorLevels(connection)))
            return;

        throw new InvalidOperationException(
            $"The MySQL database '{connection.Database}' was set up by another AAEmu server, most likely the one for ArcheAge 1.2. Nothing was changed in it. " +
            $"Give this server a database of its own in Connections:MySQLProvider:Database, for example '{moduleName}_35aac'. A missing database is created at startup. " +
            $"If this database is a copy that was made for this server, add '{OwnerRecord}' to its updates table with installed set to 1.");
    }

    /// <summary>
    /// Both versions have the same login tables, so only the mark tells their login databases apart.
    /// </summary>
    internal static bool BelongsHere(string moduleName, IReadOnlySet<string> journal, bool hasSuccessorLevels)
    {
        return journal.Contains(OwnerRecord) || (moduleName == "aaemu_game" && hasSuccessorLevels);
    }

    private static HashSet<string> ReadScriptNames(MySqlConnection connection)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT script_name FROM `updates`";
        try
        {
            using var reader = command.ExecuteReader();
            while (reader.Read())
                names.Add(reader.GetString(0));
        }
        catch (MySqlException exception) when (exception.Number == UnknownTable)
        {
            // Imported by hand and never started
        }

        return names;
    }

    private static bool HasSuccessorLevels(MySqlConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT COUNT(*) FROM information_schema.COLUMNS
            WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'characters' AND COLUMN_NAME = 'heir_exp'
            """;
        return Convert.ToInt64(command.ExecuteScalar()) > 0;
    }
}
