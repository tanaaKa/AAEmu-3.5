using System.Collections.Concurrent;

using AAEmu.Commons.Utils;
using AAEmu.Commons.Utils.DB;
using AAEmu.Game.Core.Managers.Id;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.GameData;
using AAEmu.Game.Models;
using AAEmu.Game.Models.Game;
using AAEmu.Game.Models.Game.Achievement.Enums;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Actions;

using NLog;

namespace AAEmu.Game.Core.Managers;

public class FamilyManager(IWorldManager worldManager, IChatManager chatManager, IFamilyIdManager familyIdManager) : Singleton<FamilyManager>, IFamilyManager
{
    // Numbers of the settings in content_configs
    private const uint DaysBetweenRolesSetting = 169;
    private const uint CertificateSetting = 175;
    private const uint LeaveExpPercentSetting = 177;
    private const uint RenameItemSetting = 183;
    private const uint RenameItemCountSetting = 184;
    private const uint DaysBetweenNamesSetting = 185;

    private static Logger Logger { get; } = LogManager.GetCurrentClassLogger();

    // The last open invitation of each invited character
    private readonly ConcurrentDictionary<uint, (uint InviterId, string Title)> _invitations = [];

    /// <summary>Tests replace this to do without a database</summary>
    internal static Action<Family> Store { get; set; } = StoreInDatabase;

    private Dictionary<uint, Family> _families;
    private Dictionary<uint, FamilyMember> _familyMembers;

    /// <summary>
    /// Load family data
    /// </summary>
    public void Load()
    {
        _families = [];
        _familyMembers = [];

        Logger.Info("Loading families...");
        using (var connection = MySQL.CreateConnection())
        {
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "SELECT DISTINCT family FROM characters";
                command.Prepare();
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        var familyId = reader.GetUInt32("family");
                        if (familyId == 0)
                            continue;

                        var family = new Family { Id = familyId };
                        _families.Add(family.Id, family);

                        using (var connection2 = MySQL.CreateConnection())
                        {
                            family.Load(connection2); // TODO : Maybe find a prettier way
                        }

                        foreach (var member in family.Members)
                            _familyMembers.Add(member.Id, member);
                    }
                }
            }
        }

        Logger.Info($"Loaded {_families.Count} families");
    }

    /// <summary>
    /// Force save all families
    /// </summary>
    public void SaveAllFamilies()
    {
        using var connection = MySQL.CreateConnection();
        using var transaction = connection.BeginTransaction();

        foreach (var family in _families.Values)
            family.Save(connection, transaction);

        transaction.Commit(); // TODO try/catch
    }

    /// <summary>
    /// Save family data
    /// </summary>
    /// <param name="family"></param>
    public static void SaveFamily(Family family) => Store(family);

    private static void StoreInDatabase(Family family)
    {
        using var connection = MySQL.CreateConnection();
        using var transaction = connection.BeginTransaction();

        family.Save(connection, transaction);

        transaction.Commit(); // TODO: try/catch
    }

    /// <returns>Null for a character without a family</returns>
    public Family GetFamilyOf(Character character) => _families?.GetValueOrDefault(character.Family);

    /// <summary>
    /// Gives experience to the family of a character
    /// </summary>
    public void AddExp(Character character, int amount)
    {
        if (amount <= 0 || GetFamilyOf(character) is not { } family)
            return;

        var data = GroupLevelGameData.Instance;
        bool hasRisen;
        lock (family)
        {
            family.Exp += (uint)amount;
            var level = data.GetFamilyLevel(family.Exp).Level;
            hasRisen = level > family.Level;
            family.Level = Math.Max(family.Level, level);
        }

        foreach (var member in family.Members.ToArray())
        {
            member.Character?.SendMessage($"Your family gained {amount} XP.");
            if (!hasRisen)
                continue;
            GroupLevelBuffs.Refresh(member.Character);
            member.Character?.SendMessage($"Your family has reached level {family.Level}.");
        }

        SaveFamily(family);
        SendDetails(family);
    }

    /// <summary>
    /// Shows the members a change of the family
    /// </summary>
    private static void SendDetails(Family family)
    {
        if (AppConfiguration.Instance.ExtraFeatures.FamilyDetails)
            family.SendPacket(new SCFamilyDescPacket(family));
    }

    /// <returns>The family when the character leads it</returns>
    private Family GetLedFamily(Character character)
    {
        if (character == null || GetFamilyOf(character) is not { } family)
            return null;
        if (family.GetMember(character)?.Role == FamilyRules.Steward)
            return family;

        character.SendErrorMessage(ErrorMessageType.FamilyNotOwner);
        return null;
    }

    /// <summary>
    /// Takes the Family Certificate that joining, leaving and expelling costs. Bots need none.
    /// </summary>
    /// <returns>False when the player has none</returns>
    private static bool TakeCertificate(Character payer, ItemTaskType reason)
    {
        if (!AppConfiguration.Instance.ExtraFeatures.FamilyCertificates || BotManager.IsBot(payer))
            return true;

        return TakeItem(payer, (uint)GroupLevelGameData.Instance.GetSetting(CertificateSetting, 41419), 1, reason);
    }

    private static bool HasCertificate(Character payer) =>
        !AppConfiguration.Instance.ExtraFeatures.FamilyCertificates || BotManager.IsBot(payer) ||
        payer.Inventory.CheckItems(SlotType.Inventory, (uint)GroupLevelGameData.Instance.GetSetting(CertificateSetting, 41419), 1);

    private static bool TakeItem(Character payer, uint itemId, int count, ItemTaskType reason)
    {
        if (payer.Inventory.CheckItems(SlotType.Inventory, itemId, count) &&
            payer.Inventory.ConsumeItem([SlotType.Inventory], reason, itemId, count, null) >= count)
            return true;

        payer.SendErrorMessage(ErrorMessageType.NotEnoughItem);
        return false;
    }

    /// <summary>
    /// Names the family. The first name is free, a later one costs a ticket and can be changed once a week.
    /// </summary>
    public void SetName(Character character, string name)
    {
        if (GetLedFamily(character) is not { } family)
            return;

        name = name?.Trim();
        if (!FamilyRules.IsName(name))
        {
            character.SendMessage("The name of a family has 3 to 21 letters or numbers.");
            return;
        }

        if (_families.Values.Any(other => string.Equals(other.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            character.SendMessage("There is already a family with this name.");
            return;
        }

        if (family.Name != "")
        {
            var data = GroupLevelGameData.Instance;
            var next = family.RenamedAt.AddDays(data.GetSetting(DaysBetweenNamesSetting, 7));
            if (next > DateTime.UtcNow)
            {
                character.SendMessage($"The family can be renamed again in {Math.Ceiling((next - DateTime.UtcNow).TotalDays)} day(s).");
                return;
            }

            if (!TakeItem(character, (uint)data.GetSetting(RenameItemSetting, 42620), (int)data.GetSetting(RenameItemCountSetting, 1), ItemTaskType.FamilyChangeName))
                return;
        }

        family.Name = name;
        family.RenamedAt = DateTime.UtcNow;
        SaveFamily(family);
        SendDetails(family);
        foreach (var member in family.Members.ToArray())
            member.Character?.SendMessage($"Your family is now called {name}.");
    }

    public void SetContent(Character character, string content1, string content2)
    {
        if (GetLedFamily(character) is not { } family || content1 == null || content2 == null ||
            content1.Length > FamilyRules.MaxContentLength || content2.Length > FamilyRules.MaxContentLength)
            return;

        family.Content1 = content1;
        family.Content2 = content2;
        SaveFamily(family);
        SendDetails(family);
    }

    /// <summary>
    /// Makes room for one more member with a Family Growth Ticket
    /// </summary>
    public void IncreaseMemberLimit(Character character)
    {
        if (GetLedFamily(character) is not { } family)
            return;

        var limits = GroupLevelGameData.Instance.FamilyMemberLimits;
        if (family.ExtraMembers >= limits.Count)
        {
            character.SendErrorMessage(ErrorMessageType.FamilyMaximum);
            return;
        }

        var next = limits[family.ExtraMembers];
        if (!TakeItem(character, next.ItemId, next.ItemCount, ItemTaskType.FamilyIncMember))
            return;

        family.ExtraMembers++;
        SaveFamily(family);
        SendDetails(family);
        character.SendMessage($"Your family can now have {family.MemberLimit} members.");
    }

    public void ChangeMemberRole(Character character, uint memberId, int role)
    {
        if (GetLedFamily(character) is not { } family || role is < 0 or > byte.MaxValue || family.Members.Find(other => other.Id == memberId) is not { } member)
            return;

        var data = GroupLevelGameData.Instance;
        if (!FamilyRules.CanGetRole(family, member, (byte)role, data.FamilyRoles, DateTime.UtcNow, data.GetSetting(DaysBetweenRolesSetting, 7)))
        {
            character.SendMessage("This role is taken, or the member got a new one less than a week ago.");
            return;
        }

        member.Role = (byte)role;
        member.RoleChangedAt = DateTime.UtcNow;
        SaveFamily(family);
        family.SendPacket(new SCFamilyDescPacket(family));
    }

    /// <summary>
    /// A family loses a part of its experience with every member who goes. Its level stays.
    /// </summary>
    private static void LoseExp(Family family)
    {
        lock (family)
            family.Exp = FamilyRules.GetExpAfterLeave(family.Exp, GroupLevelGameData.Instance.GetSetting(LeaveExpPercentSetting, 10));
    }

    private static void StartWaiting(uint characterId, Character character)
    {
        if (character == null || !BotManager.IsBot(character))
            RejoinWaits.Instance.Start(characterId, RejoinKind.Family);
    }

    /// <summary>
    /// Sends invite request
    /// </summary>
    /// <param name="inviter"></param>
    /// <param name="invitedCharacterName"></param>
    /// <param name="title"></param>
    public void InviteToFamily(Character inviter, string invitedCharacterName, string title)
    {
        if (inviter == null)
            return;

        var invited = worldManager.GetCharacter(invitedCharacterName);
        if (invited == null)
        {
            inviter.SendErrorMessage(ErrorMessageType.FamilyInviteOffline);
            return;
        }

        if (ReferenceEquals(invited, inviter))
        {
            inviter.SendErrorMessage(ErrorMessageType.FamilySelf);
            return;
        }

        if (invited.Family != 0)
        {
            inviter.SendErrorMessage(ErrorMessageType.FamilyOtherFamily);
            return;
        }

        if (inviter.Family != 0)
        {
            if (!_families.TryGetValue(inviter.Family, out var family))
            {
                inviter.SendErrorMessage(ErrorMessageType.FamilyNotExist);
                return;
            }

            var inviterMember = family.GetMember(inviter);
            if (inviterMember?.Role != 1)
            {
                inviter.SendErrorMessage(ErrorMessageType.FamilyNotOwner);
                return;
            }

            if (!family.HasRoom)
            {
                inviter.SendErrorMessage(ErrorMessageType.FamilyMaximum);
                return;
            }
        }

        if (RejoinWaits.Instance.Holds(invited, RejoinKind.Family, inviter) || (inviter.Family == 0 && RejoinWaits.Instance.Holds(inviter, RejoinKind.Family, inviter)))
            return;

        if (!HasCertificate(inviter))
        {
            inviter.SendErrorMessage(ErrorMessageType.NotEnoughItem);
            return;
        }

        _invitations[invited.Id] = (inviter.Id, title);
        invited.SendPacket(new SCFamilyInvitationPacket(inviter.Id, inviter.Name, 1, title));
    }

    /// <summary>
    /// Handle reply from a invite request
    /// </summary>
    /// <param name="invitorId"></param>
    /// <param name="invitedChar"></param>
    /// <param name="join"></param>
    /// <param name="title"></param>
    public void ReplyToInvite(uint invitorId, Character invitedChar, bool join, string title)
    {
        if (invitedChar == null || !_invitations.TryRemove(invitedChar.Id, out var invitation) || !join || invitation.InviterId != invitorId)
            return;
        title = invitation.Title;

        if (invitedChar.Family != 0)
        {
            invitedChar.SendErrorMessage(ErrorMessageType.FamilyAlready);
            return;
        }

        var invitor = worldManager.GetCharacterById(invitorId);
        if (invitor == null)
        {
            invitedChar.SendErrorMessage(ErrorMessageType.FamilyNoInvitor);
            return;
        }

        if (invitor.Family == 0)
        {
            if (TakeCertificate(invitor, ItemTaskType.FamilyJoin))
                CreateFamily(invitor, invitedChar, title);
            return;
        }

        // The inviter may have lost the family (or it filled up) while the invite was open.
        if (!_families.TryGetValue(invitor.Family, out var family))
        {
            invitedChar.SendErrorMessage(ErrorMessageType.FamilyNotExist);
            return;
        }

        if (!family.HasRoom)
        {
            invitedChar.SendErrorMessage(ErrorMessageType.FamilyMaximum);
            return;
        }

        if (!TakeCertificate(invitor, ItemTaskType.FamilyJoin))
            return;

        AddFamilyMember(family, invitedChar, title);
        GroupLevelBuffs.Refresh(invitedChar);
        family.SendPacket(new SCFamilyMemberAddedPacket(family, family.Members.Count - 1));
        SaveFamily(family);
    }

    private Family CreateFamily(Character invitor, Character invitedChar, string invitedCharTitle)
    {
        var family = new Family
        {
            Id = familyIdManager.GetNextId()
        };

        AddFamilyMember(family, invitor);
        AddFamilyMember(family, invitedChar, invitedCharTitle);

        _families.Add(family.Id, family);
        GroupLevelBuffs.Refresh(invitor);
        GroupLevelBuffs.Refresh(invitedChar);

        family.SendPacket(new SCFamilyCreatedPacket(family));

        SaveFamily(family);

        return family;
    }

    /// <summary>
    /// Adds a character to a family.
    /// </summary>
    /// <param name="family">The family to add the character to.</param>
    /// <param name="character">The character to add to the family.</param>
    /// <param name="title">The title given to the character by the family owner. Only used if the character is not also the owner.</param>
    /// <remarks>
    /// If the family is empty, the first call to this method will add the character as the owner of the family.
    /// The character is joined to the family chat channel.
    /// This method does not send any packets, and no checks are made as to whether the character is already in a family.
    /// </remarks>
    private void AddFamilyMember(Family family, Character character, string title = null)
    {
        if (!family.HasRoom)
            return;

        var isOwner = family.Members.Count == 0;
        var ownerFlag = (byte)(isOwner ? 1 : 0);
        if (isOwner || title == null) title = "";

        var member = GetMemberForCharacter(character, ownerFlag, title);
        family.AddMember(member);
        _familyMembers.Add(member.Id, member);
        character.Family = family.Id;

        chatManager.GetFamilyChat(family.Id)?.JoinChannel(character);
        AchievementManager.Instance.ReportEnrollment(character, CharRecordKind.EnrollFamily);
    }

    /// <summary>
    /// Called by a character when logging in. Sends the character a family description packet. Sends every other family member an Online update packet.
    /// </summary>
    /// <param name="character"></param>
    public void OnCharacterLogin(Character character)
    {
        var family = _families.GetValueOrDefault(character.Family);
        var member = _familyMembers.GetValueOrDefault(character.Id);
        if (family == null || member == null)
        {
            // Family no longer valid
            character.Family = 0;
        }
        else
        {
            // Update Member field and send family packets
            member.Character = character;

            chatManager.GetFamilyChat(family.Id)?.JoinChannel(character);
            character.SendPacket(new SCFamilyDescPacket(family));
            family.SendPacket(new SCFamilyMemberOnlinePacket(family.Id, member.Id, true));

            var today = DateTime.UtcNow.Date;
            if (member.LoginRewardDay < today && !BotManager.IsBot(character))
            {
                member.LoginRewardDay = today;
                AddExp(character, AppConfiguration.Instance.ExtraFeatures.FamilyLoginExp);
            }
        }
    }

    /// <summary>
    /// A player leaves the family with a certificate
    /// </summary>
    public void LeaveByChoice(Character character)
    {
        if (character == null || GetFamilyOf(character) == null || !TakeCertificate(character, ItemTaskType.FamilyLeave))
            return;

        LeaveFamily(character);
        StartWaiting(character.Id, character);
    }

    /// <summary>
    /// Called when a player logs out. Sends an update to every family member to mark him as offline.
    /// </summary>
    /// <param name="character"></param>
    public void OnCharacterLogout(Character character)
    {
        if (character == null || character.Family == 0)
            return;
        if (!_families.TryGetValue(character.Family, out var family))
            return;

        var member = family.GetMember(character);
        if (member == null)
            return;
        member.Character = null;

        chatManager.GetFamilyChat(family.Id)?.LeaveChannel(character);
        family.SendPacket(new SCFamilyMemberOnlinePacket(family.Id, character.Id, false), character.Id);
    }

    /// <summary>
    /// Called when a player wants to leave a family. Removes him from the family, saves it, and updates family members.
    /// </summary>
    /// <param name="character"></param>
    public void LeaveFamily(Character character)
    {
        if (character == null || character.Family == 0)
            return;

        if (!_families.TryGetValue(character.Family, out var family))
        {
            character.Family = 0;
            return;
        }

        var wasSteward = family.GetMember(character)?.Role == FamilyRules.Steward;
        character.Family = 0;
        family.RemoveMember(character);
        _familyMembers.Remove(character.Id);
        LoseExp(family);

        GroupLevelBuffs.Refresh(character);
        character.SendPacket(new SCFamilyRemovedPacket(family.Id));
        family.SendPacket(new SCFamilyMemberRemovedPacket(family.Id, false, character.Id));
        chatManager.GetFamilyChat(family.Id)?.LeaveChannel(character);

        if (family.Members.Count < 2)
        {
            DisbandFamily(family);
            return;
        }

        if (wasSteward)
        {
            // The member with the highest role leads the family from now on
            var heir = family.Members.OrderBy(member => member.Role == 0 ? byte.MaxValue : member.Role).First();
            heir.Role = FamilyRules.Steward;
            family.SendPacket(new SCFamilyOwnerChangedPacket(family.Id, heir.Id));
            family.SendPacket(new SCFamilyDescPacket(family));
        }

        SaveFamily(family); // TODO: need to think how to do right
        SendDetails(family);
    }

    /// <summary>
    /// Called when a family is disbanded (when they have less than 2 members)
    /// </summary>
    /// <param name="family"></param>
    private void DisbandFamily(Family family)
    {
        var removed = new SCFamilyRemovedPacket(family.Id);

        for (var i = family.Members.Count - 1; i > -1; i--)
        {
            var member = family.Members[i];
            if (member.Character != null)
            {
                chatManager.GetFamilyChat(family.Id)?.LeaveChannel(member.Character);
                member.Character.SendPacket(removed);
                member.Character.Family = 0;
                GroupLevelBuffs.Refresh(member.Character);
            }

            family.RemoveMember(member);
            _familyMembers.Remove(member.Id);
        }

        SaveFamily(family);
        _families.Remove(family.Id);
    }

    /// <summary>
    /// Called when a family member is kicked. Disbands the family if it has 2 members.
    /// </summary>
    /// <param name="kicker"></param>
    /// <param name="kickedId"></param>
    public void KickMember(Character kicker, uint kickedId)
    {
        if (kicker == null || kicker.Family == 0 || !_families.TryGetValue(kicker.Family, out var family))
            return;

        var kickerMember = family.GetMember(kicker);
        if (kickerMember?.Role != 1) return; // Only the steward can kick
        if (kickedId == kicker.Id)
        {
            kicker.SendErrorMessage(ErrorMessageType.FamilyKickSelf);
            return;
        }

        if (family.Members.Find(m => m.Id == kickedId) is not { } kicked || !TakeCertificate(kicker, ItemTaskType.FamilyKick))
            return;

        // Saving the family also clears it in the record of a member who is offline
        var kickedCharacter = worldManager.GetCharacterById(kickedId);
        family.RemoveMember(kicked);
        _familyMembers.Remove(kickedId);
        LoseExp(family);

        if (kickedCharacter != null)
        {
            kickedCharacter.Family = 0;
            chatManager.GetFamilyChat(family.Id)?.LeaveChannel(kickedCharacter);
            GroupLevelBuffs.Refresh(kickedCharacter);
            kickedCharacter.SendPacket(new SCFamilyRemovedPacket(family.Id));
        }

        family.SendPacket(new SCFamilyMemberRemovedPacket(family.Id, true, kickedId));
        StartWaiting(kickedId, kickedCharacter);

        if (family.Members.Count < 2)
        {
            DisbandFamily(family);
        }
        else
        {
            SaveFamily(family);
            SendDetails(family);
        }
    }

    /// <summary>
    /// Changes the title of a member
    /// </summary>
    /// <param name="owner"></param>
    /// <param name="memberId"></param>
    /// <param name="newTitle"></param>
    public void ChangeTitle(Character owner, uint memberId, string newTitle)
    {
        if (owner == null || owner.Family == 0 || !_families.TryGetValue(owner.Family, out var family))
            return;

        var ownerMember = family.GetMember(owner);
        if (ownerMember?.Role != 1) return; // Only the steward can change titles

        if (!_familyMembers.TryGetValue(memberId, out var member))
            return;
        if (family.Members.All(m => m.Id != memberId))
            return;

        member.Title = newTitle;

        family.SendPacket(new SCFamilyTitleChangedPacket(family.Id, memberId, newTitle));
        SaveFamily(family);
    }

    /// <summary>
    /// Changes the Steward of a Family
    /// </summary>
    /// <param name="previousOwner"></param>
    /// <param name="memberId"></param>
    public void ChangeOwner(Character previousOwner, uint memberId)
    {
        if (previousOwner == null || previousOwner.Family == 0 ||
            !_families.TryGetValue(previousOwner.Family, out var family))
            return;

        var previousOwnerMember = family.GetMember(previousOwner);
        if (previousOwnerMember?.Role != 1) return; // Only the steward can change owner

        if (!_familyMembers.TryGetValue(memberId, out var member))
            return;
        if (family.Members.All(m => m.Id != memberId) || memberId == previousOwner.Id)
            return;

        member.Role = 1;
        previousOwnerMember.Role = 0;

        family.SendPacket(new SCFamilyOwnerChangedPacket(family.Id, memberId));
        family.SendPacket(new SCFamilyDescPacket(family));
        SaveFamily(family);
    }

    /// <summary>
    /// Get Family by Id
    /// </summary>
    /// <param name="id"></param>
    /// <returns></returns>
    public Family GetFamily(uint id)
    {
        return _families[id];
    }

    /// <summary>
    /// Creates a Member object from a Character
    /// </summary>
    /// <param name="character"></param>
    /// <param name="owner">Is Owner Flag (role)</param>
    /// <param name="title"></param>
    /// <returns></returns>
    private static FamilyMember GetMemberForCharacter(Character character, byte owner, string title)
    {
        return new FamilyMember
        {
            Character = character,
            Id = character.Id,
            Name = character.Name,
            Role = owner,
            Title = title
        };
    }

    /// <summary>
    /// Gets FamilyId of an offline or online character
    /// </summary>
    /// <param name="characterId"></param>
    /// <returns></returns>
    public uint GetFamilyOfCharacter(uint characterId)
    {
        foreach (var family in _families.Values)
            foreach (var member in family.Members)
                if (member.Id == characterId)
                    return family.Id;

        return 0;
    }
}
