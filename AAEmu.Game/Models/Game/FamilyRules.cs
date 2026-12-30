using System.Text.RegularExpressions;

using AAEmu.Game.GameData;

namespace AAEmu.Game.Models.Game;

/// <summary>Membership rules of a family.</summary>
public static partial class FamilyRules
{
    /// <summary>Role of the steward, who leads the family</summary>
    public const byte Steward = 1;

    public const int MaxContentLength = 300;

    /// <summary>Whether another character fits in a family of <paramref name="memberCount"/>.</summary>
    public static bool HasRoom(int memberCount) => memberCount < Family.MaxMembers;

    /// <summary>
    /// How many members a family may have after it was made larger this many times
    /// </summary>
    public static int GetMemberLimit(IReadOnlyList<FamilyMemberLimit> limits, int extraMembers) =>
        extraMembers <= 0 || limits.Count == 0 ? Family.MaxMembers : limits[Math.Min(extraMembers, limits.Count) - 1].Count;

    /// <summary>The client asks for 3 to 21 letters or numbers and allows spaces between them</summary>
    public static bool IsName(string name) => name is { Length: >= 3 and <= 21 } && NameRegex().IsMatch(name);

    [GeneratedRegex(@"^[\p{L}\p{N}]+( [\p{L}\p{N}]+)*\z")]
    private static partial Regex NameRegex();

    /// <summary>Experience of a family after a member has left</summary>
    public static uint GetExpAfterLeave(uint exp, long percent) => exp - (uint)(exp * Math.Clamp(percent, 0, 100) / 100);

    /// <summary>
    /// Whether a member may get this role now. A role has only a few places and changes once a week.
    /// </summary>
    public static bool CanGetRole(Family family, FamilyMember member, byte role, IReadOnlyDictionary<byte, int> roles, DateTime now, long daysBetweenChanges)
    {
        if (role == Steward || member.Role is Steward || member.Role == role || member.RoleChangedAt.AddDays(daysBetweenChanges) > now)
            return false;
        return role == 0 || (roles.TryGetValue(role, out var places) && family.Members.Count(other => other.Role == role) < places);
    }
}
