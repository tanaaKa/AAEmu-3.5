using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Faction;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Actions;
using MySql.Data.MySqlClient;

namespace AAEmu.Game.Models.Game.Expeditions;

public class Expedition : SystemFaction
{
    private readonly List<uint> _removedMembers = [];
    private readonly Lock _membershipLock = new();

    public List<ExpeditionMember> Members { get; set; } = [];
    public List<ExpeditionRolePolicy> Policies { get; set; } = [];

    public DateTime ProtectTime { get; set; }
    public bool isDisbanded { get; set; } = false;
    public ExpeditionProgress Progress { get; } = new();

    /// <summary>Bits of what the guild is interested in</summary>
    public short Interest { get; set; }
    public string MessageTitle { get; set; } = "";
    public string MessageContent { get; set; } = "";

    /// <summary>The running war of the guild, null in peace</summary>
    public ExpeditionWar War { get; set; }

    public ExpeditionMember[] GetMembers()
    {
        lock (_membershipLock)
            return Members.ToArray();
    }

    internal void AddMember(ExpeditionMember member)
    {
        lock (_membershipLock)
            Members.Add(member);
    }

    public void RemoveMember(ExpeditionMember member)
    {
        var character = WorldManager.Instance.GetCharacterById(member.CharacterId);
        ChatManager.Instance.GetGuildChat(this).LeaveChannel(character);
        lock (_membershipLock)
        {
            Members.Remove(member);
            _removedMembers.Add(member.CharacterId);
        }
    }

    public void OnCharacterLogin(Character character)
    {
        var member = GetMember(character);
        if (member == null)
            return;

        member.Refresh(character);

        SendPacket(new SCExpeditionMemberStatusChangedPacket(member, 0));
        ChatManager.Instance.GetGuildChat(this).JoinChannel(character);
        GroupLevelBuffs.Refresh(character);
        HandInRibbon(character);
    }

    public void OnCharacterLogout(Character character)
    {
        var member = GetMember(character);
        if (member != null)
        {
            member.IsOnline = false;
            member.LastWorldLeaveTime = DateTime.UtcNow;

            SendPacket(new SCExpeditionMemberStatusChangedPacket(member, 0));
        }
        ChatManager.Instance.GetGuildChat(this).LeaveChannel(character);
    }

    public ExpeditionRolePolicy GetPolicyByRole(byte role)
    {
        foreach (var policy in Policies)
            if (policy.Role == role)
                return policy;

        return null;
    }

    public ExpeditionMember GetMember(Character character) => GetMember(character.Id);

    public ExpeditionMember GetMember(uint characterId)
    {
        lock (_membershipLock)
            return FindMember(characterId);
    }

    private ExpeditionMember FindMember(uint characterId)
    {
        foreach (var member in Members)
            if (member.CharacterId == characterId)
                return member;
        return null;
    }

    internal ExpeditionMember AwardContributionPoint(uint characterId, int points)
    {
        if (points <= 0)
            return null;

        lock (_membershipLock)
        {
            var member = FindMember(characterId);
            if (member == null || member.ContributionPoint > int.MaxValue - points)
                return null;

            member.ContributionPoint += points;
            return member;
        }
    }

    /// <summary>
    /// Takes contribution points from a member for something bought in the guild shop
    /// </summary>
    /// <returns>Null when the member does not have that many</returns>
    internal ExpeditionMember SpendContributionPoint(uint characterId, int points)
    {
        if (points <= 0)
            return null;

        lock (_membershipLock)
        {
            var member = FindMember(characterId);
            if (member == null || member.ContributionPoint < points)
                return null;

            member.ContributionPoint -= points;
            member.HasSpentContribution = true;
            return member;
        }
    }

    public void AddExp(int amount)
    {
        var added = Progress.AddExp(amount, DateTime.UtcNow, GroupLevelGameData.Instance.ExpeditionLevels);
        if (added == 0)
            return;

        // The first packet only shows the message
        SendPacket(new SCExpeditionExpAddReceivedPacket(added));
        SendDescription();
    }

    /// <param name="isLevelUp">Whether the client announces the new level</param>
    public void SendDescription(bool isLevelUp = false)
    {
        if (AppConfiguration.Instance.Expedition is not { SendDescription: false })
            SendPacket(new SCExpeditionDescReceivedPacket(this, isLevelUp));
    }

    /// <summary>
    /// The guild goes up a level when it has the experience and its leader has the ribbon for it.
    /// This happens with the button of the guild window, after a finished quest and at login.
    /// </summary>
    public void HandInRibbon(Character character)
    {
        if (character.Id != OwnerId || GroupLevelGameData.Instance.GetExpeditionLevel(Progress.Level + 1) is not { ItemId: > 0 } next ||
            Progress.Exp < next.TotalExp || !character.Inventory.CheckItems(SlotType.Inventory, next.ItemId, next.ItemCount))
            return;

        if (character.Inventory.ConsumeItem([SlotType.Inventory], ItemTaskType.QuestRemoveSupplies, next.ItemId, next.ItemCount, null) > 0)
            RaiseLevel(next.Level, true);
    }

    /// <returns>False when this is not the next level or the experience is missing</returns>
    public bool RaiseLevel(uint level, bool isExpNeeded)
    {
        if (GroupLevelGameData.Instance.GetExpeditionLevel(level) is not { } next || !Progress.TryRaise(next, isExpNeeded))
            return false;

        SendDescription(true);
        ExpeditionMember[] members;
        lock (_membershipLock)
            members = Members.ToArray();
        foreach (var member in members)
        {
            if (WorldManager.Instance.GetCharacterById(member.CharacterId) is not { } character)
                continue;
            GroupLevelBuffs.Refresh(character);
            character.SendMessage($"{Name} has reached guild level {level}.");
        }

        return true;
    }

    /// <returns>False when nothing had to be saved</returns>
    public bool SaveProgress(MySqlConnection connection, MySqlTransaction transaction)
    {
        if (isDisbanded || Progress.TakeChange() is not { } progress)
            return false;

        using var command = connection.CreateCommand();
        command.Connection = connection;
        command.Transaction = transaction;
        command.CommandText = "UPDATE expeditions SET `level` = @level, `exp` = @exp, `daily_exp` = @daily_exp, `exp_updated_at` = @exp_updated_at WHERE `id` = @id";
        command.Parameters.AddWithValue("@level", progress.Level);
        command.Parameters.AddWithValue("@exp", progress.Exp);
        command.Parameters.AddWithValue("@daily_exp", progress.DailyExp);
        command.Parameters.AddWithValue("@exp_updated_at", progress.UpdatedAt);
        command.Parameters.AddWithValue("@id", Id);
        command.ExecuteNonQuery();
        return true;
    }

    public void SendPacket(GamePacket packet)
    {
        ExpeditionMember[] members;
        lock (_membershipLock)
            members = Members.ToArray();
        foreach (var member in members)
            WorldManager.Instance.GetCharacterById(member.CharacterId)?.SendPacket(packet);
    }

    public void Save(MySqlConnection connection, MySqlTransaction transaction)
    {
        uint[] removed;
        lock (_membershipLock)
        {
            removed = [.. _removedMembers];
            _removedMembers.Clear();
        }

        if (removed.Length > 0)
        {
            // The guild number keeps those who joined another guild in the meantime
            var removedMembers = string.Join(",", removed);

            using (var command = connection.CreateCommand())
            {
                command.Connection = connection;
                command.Transaction = transaction;

                command.CommandText = $"DELETE FROM expedition_members WHERE character_id IN ({removedMembers}) AND expedition_id = @id";
                command.Parameters.AddWithValue("@id", (uint)Id);
                command.Prepare();
                command.ExecuteNonQuery();
            }

            using (var command = connection.CreateCommand())
            {
                command.Connection = connection;
                command.Transaction = transaction;

                command.CommandText = $"UPDATE characters SET expedition_id = 0 WHERE `characters`.`id` IN ({removedMembers}) AND `expedition_id` = @id";
                command.Parameters.AddWithValue("@id", (uint)Id);
                command.Prepare();
                command.ExecuteNonQuery();
            }
        }

        if (isDisbanded)
        {
            using (var command = connection.CreateCommand())
            {
                command.Connection = connection;
                command.Transaction = transaction;
                command.CommandText = "DELETE FROM expeditions WHERE `id` = @id";
                command.Parameters.AddWithValue("@id", this.Id);
                command.ExecuteNonQuery();
            }

            using (var command = connection.CreateCommand())
            {
                command.Connection = connection;
                command.Transaction = transaction;
                command.CommandText = "DELETE FROM expedition_role_policies WHERE `expedition_id` = @id";
                command.Parameters.AddWithValue("@id", this.Id);
                command.ExecuteNonQuery();
            }

            using (var command = connection.CreateCommand())
            {
                command.Connection = connection;
                command.Transaction = transaction;
                command.CommandText = "DELETE FROM expedition_members WHERE `expedition_id` = @id";
                command.Parameters.AddWithValue("@id", this.Id);
                command.ExecuteNonQuery();
            }
        }
        else
        {
            using (var command = connection.CreateCommand())
            {
                command.Connection = connection;
                command.Transaction = transaction;

                command.CommandText =
                    "INSERT INTO expeditions(`id`,`owner`,`owner_name`,`name`,`mother`,`created_at`,`interest`,`motd_title`,`motd_content`,`protect_until`) " +
                    "VALUES (@id, @owner, @owner_name, @name, @mother, @created_at, @interest, @motd_title, @motd_content, @protect_until) " +
                    "ON DUPLICATE KEY UPDATE `owner` = @owner, `owner_name` = @owner_name, `name` = @name, `mother` = @mother, `created_at` = @created_at, " +
                    "`interest` = @interest, `motd_title` = @motd_title, `motd_content` = @motd_content, `protect_until` = @protect_until";
                command.Parameters.AddWithValue("@id", this.Id);
                command.Parameters.AddWithValue("@owner", this.OwnerId);
                command.Parameters.AddWithValue("@owner_name", this.OwnerName);
                command.Parameters.AddWithValue("@name", this.Name);
                command.Parameters.AddWithValue("@mother", this.MotherId);
                command.Parameters.AddWithValue("@created_at", this.Created);
                command.Parameters.AddWithValue("@interest", Interest);
                command.Parameters.AddWithValue("@motd_title", MessageTitle);
                command.Parameters.AddWithValue("@motd_content", MessageContent);
                command.Parameters.AddWithValue("@protect_until", ProtectTime > DateTime.UnixEpoch ? ProtectTime : DBNull.Value);
                command.ExecuteNonQuery();
            }

            foreach (var member in GetMembers())
                member.Save(connection, transaction);

            foreach (var policy in Policies)
                policy.Save(connection, transaction);
        }
    }

    public void OnCharacterRefresh(Character character)
    {
        var member = GetMember(character);
        if (member == null)
            return;
        member.Refresh(character);
        SendPacket(new SCExpeditionMemberStatusChangedPacket(member, 0));
    }
}
