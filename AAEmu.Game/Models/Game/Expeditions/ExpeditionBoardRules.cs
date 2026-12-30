namespace AAEmu.Game.Models.Game.Expeditions;

/// <param name="Interest">Bits of what the guild is interested in</param>
public sealed record ExpeditionNotice(uint ExpeditionId, short Interest, string Introduction, DateTime CreatedAt, DateTime ExpiresAt);

/// <param name="Side">Faction that the applicant belonged to, without its nation or guild</param>
public sealed record ExpeditionApplication(uint ExpeditionId, uint CharacterId, string Name, byte Level, byte HeirLevel, uint Side, string Memo, DateTime AppliedAt)
{
    public static ExpeditionApplication Empty { get; } = new(0, 0, "", 0, 0, 0, "", DateTime.UnixEpoch);
}

/// <summary>A row of the recruitment board as a player sees it</summary>
public sealed record ExpeditionBoardRow(uint ExpeditionId, string Name, int Level, string OwnerName, string Introduction, DateTime CreatedAt, DateTime ExpiresAt,
    short Interest, int MemberCount, bool HasApplied)
{
    public static ExpeditionBoardRow Empty { get; } = new(0, "", 0, "", "", DateTime.UnixEpoch, DateTime.UnixEpoch, 0, 0, false);
}

/// <summary>What a player looks for on the recruitment board</summary>
public readonly record struct ExpeditionBoardQuery(bool OnlyApplied, int Page, ushort Interest, uint LevelFrom, uint LevelTo, string Name, byte Sort);

public static class ExpeditionBoardRules
{
    /// <summary>Rows of a page in the window of the client</summary>
    public const int PageRows = 15;

    /// <summary>Rows of the applicant list in the window of the client</summary>
    public const int ApplicantRows = 50;

    /// <summary>The six interests that a guild can pick</summary>
    public const int InterestBits = 0x3F;

    public const int MaxTextLength = 300;

    /// <summary>
    /// Filters and sorts the board and cuts out one page
    /// </summary>
    /// <returns>How many rows fit in total, the number of the page and its rows</returns>
    public static (int Total, int Page, List<ExpeditionBoardRow> Rows) Search(IEnumerable<ExpeditionBoardRow> board, ExpeditionBoardQuery query)
    {
        var interest = query.Interest & InterestBits;
        var found = board.Where(row =>
            (!query.OnlyApplied || row.HasApplied) &&
            (query.LevelFrom == 0 || row.Level >= query.LevelFrom) &&
            (query.LevelTo == 0 || row.Level <= query.LevelTo) &&
            (interest is 0 or InterestBits || (row.Interest & interest) != 0) &&
            (string.IsNullOrWhiteSpace(query.Name) || row.Name.Contains(query.Name.Trim(), StringComparison.OrdinalIgnoreCase)));
        var sorted = (query.Sort switch
        {
            2 => found.OrderByDescending(row => row.MemberCount),
            3 => found.OrderByDescending(row => row.Level),
            4 => found.OrderBy(row => row.Name, StringComparer.OrdinalIgnoreCase),
            _ => found.OrderByDescending(row => row.CreatedAt)
        }).ThenBy(row => row.ExpeditionId).ToList();

        var page = Math.Clamp(query.Page, 1, Math.Max(1, (sorted.Count + PageRows - 1) / PageRows));
        return (sorted.Count, page, sorted.Skip((page - 1) * PageRows).Take(PageRows).ToList());
    }

    public static bool IsText(string text) => text != null && text.Length <= MaxTextLength;
}
