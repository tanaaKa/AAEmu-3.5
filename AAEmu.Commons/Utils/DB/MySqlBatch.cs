using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

using MySql.Data.MySqlClient;

namespace AAEmu.Commons.Utils.DB;

/// <summary>
/// Gathers the rows many owners write through <see cref="MySqlRows"/> on this thread and sends them together.
/// Gathering takes no time at the database, so the game only has to stand still for that part of a save.
/// </summary>
public sealed class MySqlBatch : IDisposable
{
    [ThreadStatic]
    private static MySqlBatch s_current;

    private readonly List<Group> _groups = [];
    private readonly Dictionary<(string Insert, string Suffix), Group> _groupsByInsert = [];
    private readonly List<Action<MySqlConnection, MySqlTransaction>> _first = [];
    private readonly Dictionary<string, List<object[]>> _deletedRows = [];
    private readonly List<(MySqlSavedParts Owner, string Part, UInt128 Content, int Version)> _pending = [];

    private MySqlBatch() { }

    /// <summary>The batch that gathers on this thread, null when rows are written at once</summary>
    public static MySqlBatch Current => s_current;

    /// <summary>What was saved before for the owner whose rows follow</summary>
    public MySqlSavedParts Owner { get; set; }

    /// <summary>Commands sent so far</summary>
    public int Commands { get; private set; }

    /// <summary>Rows gathered so far</summary>
    public int Rows => _groups.Sum(group => group.Rows.Count);

    /// <summary>Starts to gather on this thread until the batch is sent or disposed</summary>
    public static MySqlBatch Start()
    {
        if (s_current != null)
            throw new InvalidOperationException("This thread already gathers rows.");

        return s_current = new MySqlBatch();
    }

    /// <summary>Leaves a write that is not made of plain rows for the time of sending, where it comes before all rows</summary>
    /// <param name="write">The write, with values that were taken already</param>
    public void Defer(Action<MySqlConnection, MySqlTransaction> write)
    {
        _first.Add(write);
    }

    /// <summary>
    /// Whether the last save of the owner already wrote exactly these rows. Otherwise they count as written once this save is through.
    /// </summary>
    public bool IsSaved(string part, IReadOnlyList<object[]> rows, bool force = false)
    {
        if (Owner == null)
            return false;

        var content = Content(rows);
        if (Owner.IsSaved(part, content, out var version) && !force)
            return true;

        _pending.Add((Owner, part, content, version));
        return false;
    }

    internal void Add(string insert, IEnumerable<object[]> rows, string suffix)
    {
        GroupOf(insert, suffix).Rows.AddRange(rows);
    }

    internal void AddRewrite(string delete, object owner, string insert, IEnumerable<object[]> rows)
    {
        var group = GroupOf(insert, "");
        group.Delete = delete;
        group.DeletedOwners.Add(owner);
        group.Rows.AddRange(rows);
    }

    internal void AddDelete(string delete, IEnumerable<object[]> keys)
    {
        if (!_deletedRows.TryGetValue(delete, out var all))
            _deletedRows.Add(delete, all = []);
        all.AddRange(keys);
    }

    /// <summary>
    /// Sends the gathered deletes of single rows. Whoever has to fall back to another way of writing the rows
    /// sends them first, the owners do not name them a second time.
    /// </summary>
    public void SendDeletes(MySqlConnection connection, MySqlTransaction transaction)
    {
        Dispose();
        foreach (var (delete, keys) in _deletedRows)
        {
            MySqlRows.DeleteRows(connection, transaction, delete, keys);
            Commands += (keys.Count + MySqlRows.RowsPerCommand - 1) / MySqlRows.RowsPerCommand;
        }

        _deletedRows.Clear();
    }

    private Group GroupOf(string insert, string suffix)
    {
        if (_groupsByInsert.TryGetValue((insert, suffix), out var group))
            return group;

        group = new Group(insert, suffix);
        _groupsByInsert.Add((insert, suffix), group);
        _groups.Add(group);
        return group;
    }

    /// <summary>Stops gathering and sends everything within the transaction</summary>
    public void Send(MySqlConnection connection, MySqlTransaction transaction)
    {
        SendDeletes(connection, transaction);
        foreach (var write in _first)
            write(connection, transaction);

        foreach (var group in _groups)
        {
            foreach (var owners in group.DeletedOwners.Chunk(MySqlRows.RowsPerCommand))
            {
                MySqlRows.Delete(connection, transaction, group.Delete, owners);
                Commands++;
            }

            MySqlRows.Write(connection, transaction, group.Insert, group.Rows, group.Suffix);
            Commands += (group.Rows.Count + MySqlRows.RowsPerCommand - 1) / MySqlRows.RowsPerCommand;
        }

        Commands += _first.Count;
    }

    /// <summary>The transaction is through, from now on the rows count as saved</summary>
    public void Committed()
    {
        foreach (var (owner, part, content, version) in _pending)
            owner.Remember(part, content, version);
        _pending.Clear();
    }

    /// <summary>Stops gathering</summary>
    public void Dispose()
    {
        if (ReferenceEquals(s_current, this))
            s_current = null;
    }

    private static UInt128 Content(IReadOnlyList<object[]> rows)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<byte> length = stackalloc byte[4];
        foreach (var row in rows)
        {
            foreach (var value in row)
            {
                var bytes = value as byte[] ?? Encoding.UTF8.GetBytes(value is DateTime time
                    ? time.Ticks.ToString(CultureInfo.InvariantCulture)
                    : Convert.ToString(value, CultureInfo.InvariantCulture) ?? "");
                BinaryPrimitives.WriteInt32LittleEndian(length, value is null or DBNull ? -1 : bytes.Length);
                hash.AppendData(length);
                hash.AppendData(bytes);
            }
        }

        return BinaryPrimitives.ReadUInt128LittleEndian(hash.GetHashAndReset());
    }

    private sealed class Group(string insert, string suffix)
    {
        public string Insert { get; } = insert;
        public string Suffix { get; } = suffix;
        public string Delete { get; set; }
        public List<object> DeletedOwners { get; } = [];
        public List<object[]> Rows { get; } = [];
    }
}
