using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game.Char;
using MySql.Data.MySqlClient;

namespace AAEmu.Game.Models.Game;

public class Family : PacketMarshaler
{
    /// <summary>How many members a family has room for before it is made larger</summary>
    public const int MaxMembers = 8;

    private readonly List<uint> _removedMembers = [];

    public uint Id { get; init; }
    public List<FamilyMember> Members { get; } = [];
    public uint Exp { get; set; }

    /// <summary>Stays when the family loses experience</summary>
    public uint Level { get; set; } = 1;
    public string Name { get; set; } = "";
    public string Content1 { get; set; } = "";
    public string Content2 { get; set; } = "";

    /// <summary>How many times the family was made larger</summary>
    public int ExtraMembers { get; set; }
    public DateTime RenamedAt { get; set; } = DateTime.UnixEpoch;

    public int MemberLimit => FamilyRules.GetMemberLimit(GroupLevelGameData.Instance.FamilyMemberLimits, ExtraMembers);

    public bool HasRoom => Members.Count < MemberLimit;

    /// <summary>
    /// Everything about the family. The part behind the members comes from a later version of the client and is a guess for this one.
    /// </summary>
    public override PacketStream Write(PacketStream stream)
    {
        var hasDetails = AppConfiguration.Instance.ExtraFeatures.FamilyDetails;
        var members = Members.ToArray();
        stream.Write(Id);
        stream.Write(members.Length);
        foreach (var member in members)
            member.Write(stream, hasDetails);
        if (!hasDetails)
            return stream;

        stream.Write(Name);
        stream.Write(Level);
        stream.Write(Exp);
        stream.Write(Content1);
        stream.Write(Content2);
        stream.Write((uint)ExtraMembers);
        stream.Write(0L); // time of the next reset
        stream.Write(RenamedAt);
        stream.Write(0);  // number of rights
        return stream;
    }

    public void AddMember(FamilyMember member)
    {
        Members.Add(member);
    }

    public void RemoveMember(FamilyMember member)
    {
        Members.Remove(member);
        _removedMembers.Add(member.Id);
    }

    public void RemoveMember(Character character)
    {
        var member = GetMember(character);
        RemoveMember(member);
        character.Family = 0;
    }

    public FamilyMember GetMember(Character character)
    {
        foreach (var member in Members)
            if (member.Id == character.Id)
                return member;

        return null;
    }

    public void SendPacket(GamePacket packet, uint exclude = 0)
    {
        foreach (var member in Members.ToArray())
            if (member.Id != exclude)
                member.Character?.SendPacket(packet);
    }

    public void Load(MySqlConnection connection)
    {
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT * FROM families WHERE id = @id";
            command.Parameters.AddWithValue("@id", Id);
            using var reader = command.ExecuteReader();
            if (reader.Read())
            {
                Exp = reader.GetUInt32("exp");
                Level = reader.GetUInt32("level");
                Name = reader.GetString("name");
                Content1 = reader.GetString("content1");
                Content2 = reader.GetString("content2");
                ExtraMembers = reader.GetInt32("extra_members");
                RenamedAt = reader.IsDBNull(reader.GetOrdinal("renamed_at")) ? DateTime.UnixEpoch : reader.GetDateTime("renamed_at");
            }
        }

        using (var command = connection.CreateCommand())
        {
            // A server that stops before a character is saved leaves a member row behind
            // Only members whose own record names this family count, so nobody ends up in two families
            command.CommandText = "SELECT family_members.*, characters.level AS character_level FROM family_members " +
                                  "JOIN characters ON characters.id = family_members.character_id " +
                                  "WHERE family_members.family_id=@family_id AND characters.family=family_members.family_id";
            command.Parameters.AddWithValue("family_id", Id);
            command.Prepare();
            using (var reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    var member = new FamilyMember
                    {
                        Id = reader.GetUInt32("character_id"), Name = reader.GetString("name"), Role = reader.GetByte("role"),
                        Title = reader.GetString("title"), SavedLevel = reader.GetByte("character_level"),
                        RoleChangedAt = reader.IsDBNull(reader.GetOrdinal("role_changed_at")) ? DateTime.UnixEpoch : reader.GetDateTime("role_changed_at"),
                        LoginRewardDay = reader.IsDBNull(reader.GetOrdinal("login_reward_day")) ? DateTime.UnixEpoch : reader.GetDateTime("login_reward_day")
                    };
                    AddMember(member);
                }
            }
        }
    }

    public void Save(MySqlConnection connection, MySqlTransaction transaction)
    {
        if (_removedMembers.Count > 0)
        {
            var removedMembers = string.Join(",", _removedMembers);

            using (var command = connection.CreateCommand())
            {
                command.Connection = connection;
                command.Transaction = transaction;

                command.CommandText = $"DELETE FROM family_members WHERE character_id IN ({removedMembers})";
                command.Parameters.AddWithValue("@family_id", Id);
                command.Prepare();
                command.ExecuteNonQuery();
            }

            using (var command = connection.CreateCommand())
            {
                command.Connection = connection;
                command.Transaction = transaction;

                command.CommandText = $"UPDATE characters SET family = 0 WHERE `characters`.`id` IN ({removedMembers})";
                command.Parameters.AddWithValue("@family_id", Id);
                command.Prepare();
                command.ExecuteNonQuery();
            }

            _removedMembers.Clear();
        }

        using (var command = connection.CreateCommand())
        {
            command.Connection = connection;
            command.Transaction = transaction;
            command.CommandText = Members.Count == 0 ? "DELETE FROM families WHERE id = @id"
                : "REPLACE INTO families(`id`,`exp`,`level`,`name`,`content1`,`content2`,`extra_members`,`renamed_at`) VALUES (@id,@exp,@level,@name,@content1,@content2,@extra_members,@renamed_at)";
            command.Parameters.AddWithValue("@id", Id);
            command.Parameters.AddWithValue("@exp", Exp);
            command.Parameters.AddWithValue("@level", Level);
            command.Parameters.AddWithValue("@name", Name);
            command.Parameters.AddWithValue("@content1", Content1);
            command.Parameters.AddWithValue("@content2", Content2);
            command.Parameters.AddWithValue("@extra_members", ExtraMembers);
            command.Parameters.AddWithValue("@renamed_at", RenamedAt > DateTime.UnixEpoch ? RenamedAt : DBNull.Value);
            command.ExecuteNonQuery();
        }

        using (var command = connection.CreateCommand())
        {
            command.Connection = connection;
            command.Transaction = transaction;
            foreach (var member in Members)
            {
                command.CommandText = "REPLACE INTO " +
                                      "family_members(`character_id`,`family_id`,`name`,`role`,`title`,`role_changed_at`,`login_reward_day`)" +
                                      " VALUES " +
                                      "(@character_id,@family_id,@name,@role,@title,@role_changed_at,@login_reward_day)";
                command.Parameters.AddWithValue("@character_id", member.Id);
                command.Parameters.AddWithValue("@family_id", Id);
                command.Parameters.AddWithValue("@name", member.Name);
                command.Parameters.AddWithValue("@role", member.Role);
                command.Parameters.AddWithValue("@title", member.Title);
                command.Parameters.AddWithValue("@role_changed_at", member.RoleChangedAt > DateTime.UnixEpoch ? member.RoleChangedAt : DBNull.Value);
                command.Parameters.AddWithValue("@login_reward_day", member.LoginRewardDay > DateTime.UnixEpoch ? member.LoginRewardDay : DBNull.Value);
                command.ExecuteNonQuery();
                command.Parameters.Clear();
            }
        }
    }
}

public class FamilyMember
{
    public Character Character { get; set; }

    public uint Id { get; set; }
    public string Name { get; set; }
    public byte Role { get; set; }
    public bool Online => Character != null;
    public string Title { get; set; }

    /// <summary>Level from the last save, for members who are offline</summary>
    public byte SavedLevel { get; set; }
    public byte Level => Character?.Level ?? SavedLevel;
    public DateTime RoleChangedAt { get; set; } = DateTime.UnixEpoch;

    /// <summary>The last day on which the family got experience for the login of this member</summary>
    public DateTime LoginRewardDay { get; set; } = DateTime.UnixEpoch;

    public PacketStream Write(PacketStream stream, bool hasDetails)
    {
        stream.Write(Id);
        stream.Write(Name);
        if (hasDetails)
        {
            stream.Write(Level);
            stream.Write(Character?.HeirLevel ?? (byte)0);
        }

        stream.Write(Role);
        stream.Write(Online);
        stream.Write(Title);
        if (hasDetails)
            stream.Write(RoleChangedAt);
        return stream;
    }
}
