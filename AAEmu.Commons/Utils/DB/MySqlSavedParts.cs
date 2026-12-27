namespace AAEmu.Commons.Utils.DB;

/// <summary>
/// Remembers what the last save wrote for one owner, so that a part that is still the same is not written again
/// </summary>
public sealed class MySqlSavedParts
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, UInt128> _parts = [];
    private int _version;

    /// <summary>
    /// Forgets everything. Needed whenever the rows of the owner are written outside a gathered save.
    /// </summary>
    public void Forget()
    {
        lock (_lock)
        {
            _parts.Clear();
            _version++;
        }
    }

    internal bool IsSaved(string part, UInt128 content, out int version)
    {
        lock (_lock)
        {
            version = _version;
            return _parts.TryGetValue(part, out var saved) && saved == content;
        }
    }

    internal void Remember(string part, UInt128 content, int version)
    {
        lock (_lock)
        {
            // Somebody else has written the owner since this content was taken
            if (version == _version)
                _parts[part] = content;
        }
    }
}
