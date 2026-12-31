using System.Collections.Concurrent;
using System.Numerics;
using System.Text.RegularExpressions;

using AAEmu.Commons.Utils;
using AAEmu.Commons.Utils.DB;
using AAEmu.Game.Core.Managers.Id;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Network.Connections;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.GameData;
using AAEmu.Game.Models;
using AAEmu.Game.Models.Game.Achievement.Enums;
using AAEmu.Game.Models.Game;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Expeditions;
using AAEmu.Game.Models.Game.Faction;
using AAEmu.Game.Models.Game.Items.Actions;
using AAEmu.Game.Models.Game.Team;
using AAEmu.Game.Models.StaticValues;
using MySql.Data.MySqlClient;

namespace AAEmu.Game.Core.Managers;

public class ExpeditionManager(IExpeditionIdManager expeditionIdManager, ITeamManager teamManager, IWorldManager worldManager, IChatManager chatManager) : Singleton<ExpeditionManager>, IExpeditionManager
{
    private static NLog.Logger Logger { get; } = NLog.LogManager.GetCurrentClassLogger();

    //private ExpeditionConfig _config;
    private Regex _nameRegex;

    // Guilds are founded while other threads look through all of them
    private ConcurrentDictionary<FactionsEnum, Expedition> _expeditions;

    // The last open invitation of each invited character
    private readonly ConcurrentDictionary<uint, FactionsEnum> _invitations = new();

    public IEnumerable<Expedition> Expeditions { get => _expeditions.Values; }

    private Expedition Create(string name, Character owner)
    {
        var expedition = new Expedition
        {
            Id = (FactionsEnum)expeditionIdManager.GetNextId(),
            MotherId = owner.Faction.Id,
            Name = name,
            OwnerId = owner.Id,
            OwnerName = owner.Name,
            UnitOwnerType = 0,
            PoliticalSystem = 1,
            Created = DateTime.UtcNow,
            AggroLink = false,
            DiplomacyTarget = false,
            Members = []
        };
        expedition.Policies = GetDefaultPolicies(expedition.Id);

        var member = GetMemberFromCharacter(expedition, owner, true);

        expedition.AddMember(member);

        return expedition;
    }

    /// <summary>
    /// Загружает данные экспедиций (гильдий) из базы MySQL.
    /// Источники данных:
    /// <list type="bullet">
    ///   <item><description>Таблица <c>expeditions</c> — список гильдий (id, mother, name, owner, owner_name, created_at).</description></item>
    ///   <item><description>Таблица <c>expedition_members</c> — члены гильдии (character_id, expedition_id, name, level, role, last_leave_time, ability1, ability2, ability3, memo).</description></item>
    ///   <item><description>Таблица <c>expedition_role_policies</c> — права ролей (expedition_id, role, name, dominion_declare, invite, expel, promote, dismiss, chat, manager_chat, siege_master, join_siege).</description></item>
    /// </list>
    /// Также использует <see cref="AppConfiguration.Expedition"/> для регулярного выражения названия и базовых политик ролей.
    /// Связанные сетевые пакеты (имена и opcodes восстановлены из IDA Pro MCP, x2game-dev.dll):
    /// <list type="bullet">
    ///   <item><description>C2G: CSCreateExpeditionPacket (0x004), CSChangeExpeditionRolePolicyPacket (0x006), CSChangeExpeditionMemberRolePacket (0x007), CSChangeExpeditionOwnerPacket (0x008), CSReplyExpeditionInvitationPacket (0x00D).</description></item>
    ///   <item><description>G2C: SCExpeditionListPacket (0x00A), SCExpeditionRolePolicyListPacket (0x00D), SCExpeditionRolePolicyChangedPacket (0x00E), SCExpeditionRoleChangedPacket (0x00F), SCExpeditionOwnerChangedPacket (0x010), SCExpeditionCreatedPacket (0x015), SCExpeditionDismissedPacket (0x017), SCExpeditionInvitationPacket (0x02D), SCExpeditionMemberListPacket (0x023), SCExpeditionMemberListEndPacket (0x024).</description></item>
    ///   <item><description>WZ/Unit: WZFactionListPacket (0x013), WZFactionCreatedPacket (0x015), WZUnitExpeditionChangedPacket (0x01A), UnitExpeditionChangedPacket (0x02F), WZExpeditionWarStatePacket (0x01B).</description></item>
    ///   <item><description>SCSetExpeditionProtectDatePacket (0x022) используется для защиты гильдии.</description></item>
    /// </list>
    /// Сверка структур пакетов с IDA Pro MCP (x2game_dump.dll, ArcheAge 3.5.0.3): именованные структуры пакетов в IDB не обнаружены, opcodes и имена взяты из x2game-dev.dll (10.0.2.13-cn).
    /// </summary>
    public void Load()
    {
        _expeditions = [];
        _nameRegex = new Regex(AppConfiguration.Instance.Expedition.NameRegex, RegexOptions.Compiled);

        using (var connection = MySQL.CreateConnection())
        {
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "SELECT * FROM expeditions";
                command.Prepare();
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        var expedition = new Expedition
                        {
                            Id = (FactionsEnum)reader.GetUInt32("id"),
                            MotherId = (FactionsEnum)reader.GetUInt32("mother"),
                            Name = reader.GetString("name"),
                            OwnerId = reader.GetUInt32("owner"),
                            OwnerName = reader.GetString("owner_name"),
                            UnitOwnerType = 0,
                            PoliticalSystem = 1,
                            Created = reader.GetDateTime("created_at"),
                            AggroLink = false,
                            DiplomacyTarget = false,
                            Interest = reader.GetInt16("interest"),
                            MessageTitle = reader.GetString("motd_title"),
                            MessageContent = reader.GetString("motd_content"),
                            ProtectTime = reader.IsDBNull(reader.GetOrdinal("protect_until")) ? DateTime.MinValue : reader.GetDateTime("protect_until")
                        };

                        expedition.Progress.Restore(reader.GetUInt32("level"), reader.GetUInt32("exp"), reader.GetUInt32("daily_exp"), reader.GetDateTime("exp_updated_at"));

                        _expeditions[expedition.Id] = expedition;
                    }
                }
            }

            foreach (var expedition in _expeditions.Values)
            {
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = "SELECT * FROM expedition_members WHERE expedition_id = @expedition_id";
                    command.Parameters.AddWithValue("@expedition_id", expedition.Id);
                    command.Prepare();
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            var member = new ExpeditionMember
                            {
                                CharacterId = reader.GetUInt32("character_id"),
                                ExpeditionId = (FactionsEnum)reader.GetUInt32("expedition_id"),
                                Role = reader.GetByte("role"),
                                Memo = reader.GetString("memo"),
                                ContributionPoint = reader.GetInt32("contribution_point"),
                                LastWorldLeaveTime = reader.GetDateTime("last_leave_time"),
                                Name = reader.GetString("name"),
                                Level = reader.GetByte("level"),
                                Abilities =
                                [
                                    reader.GetByte("ability1"), reader.GetByte("ability2"), reader.GetByte("ability3")
                                ],
                                IsOnline = false,
                                InParty = false
                            };
                            expedition.AddMember(member);
                        }
                    }
                }

                using (var command = connection.CreateCommand())
                {
                    command.CommandText =
                        "SELECT * FROM expedition_role_policies WHERE expedition_id = @expedition_id";
                    command.Parameters.AddWithValue("@expedition_id", expedition.Id);
                    command.Prepare();
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            var policy = new ExpeditionRolePolicy
                            {
                                ExpeditionId = (FactionsEnum)reader.GetUInt32("expedition_id"),
                                Role = reader.GetByte("role"),
                                Name = reader.GetString("name"),
                                DominionDeclare = reader.GetBoolean("dominion_declare"),
                                Invite = reader.GetBoolean("invite"),
                                Expel = reader.GetBoolean("expel"),
                                Promote = reader.GetBoolean("promote"),
                                Dismiss = reader.GetBoolean("dismiss"),
                                Chat = reader.GetBoolean("chat"),
                                ManagerChat = reader.GetBoolean("manager_chat"),
                                SiegeMaster = reader.GetBoolean("siege_master"),
                                JoinSiege = reader.GetBoolean("join_siege")
                            };
                            expedition.Policies.Add(policy);
                        }
                    }
                }
            }
        }

        RejoinWaits.Instance.Load();
        ExpeditionBoard.Instance.Load();
        ExpeditionWars.Instance.Load();
        ExpeditionWars.Instance.Resume(_expeditions);
    }

    public static List<ExpeditionRolePolicy> GetDefaultPolicies(FactionsEnum expeditionId)
    {
        var res = new List<ExpeditionRolePolicy>();
        foreach (var rolePolicy in AppConfiguration.Instance.Expedition.RolePolicies)
        {
            var policy = rolePolicy.Clone();
            policy.ExpeditionId = expeditionId;
            res.Add(policy);
        }

        return res;
    }

    public Expedition GetExpedition(FactionsEnum id)
    {
        if (_expeditions.TryGetValue(id, out var expedition))
            return expedition;
        return null;
    }

    public void CreateExpedition(string name, GameConnection connection)
    {
        var owner = connection.ActiveChar;
        if (owner.Expedition != null)
        {
            connection.ActiveChar.SendErrorMessage(ErrorMessageType.ExpeditionAlreadyMember);
            return;
        }

        if (RejoinWaits.Instance.Holds(owner, RejoinKind.Guild, owner))
            return;

        if (name.Length > 32)
        {
            connection.ActiveChar.SendErrorMessage(ErrorMessageType.ExpeditionNameLength);
            return;
        }

        if (!_nameRegex.IsMatch(name))
        {
            connection.ActiveChar.SendErrorMessage(ErrorMessageType.ExpeditionNameCharacter);
            return;
        }

        foreach (var exp in _expeditions.Values)
            if (name.Equals(exp.Name, StringComparison.OrdinalIgnoreCase))
            {
                connection.ActiveChar.SendErrorMessage(ErrorMessageType.ExpeditionNameExist);
                return;
            }

        // ----------------- Conditions, can change this...
        var team = teamManager.GetActiveTeamByUnit(owner.Id);
        if (team == null)// || !team.IsParty)
        {
            // We send the same error on number of party members when we don't have a party
            connection.ActiveChar.SendErrorMessage(ErrorMessageType.ExpeditionCreateMember);
            return;
        }

        // Check the number of members in the party that meet the requirements
        List<TeamMember> validMembers = [];
        List<TeamMember> teamMembers = [.. team.Members.ToList()];

        foreach (var m in teamMembers)
        {
            if (m?.Character == null)
                continue;

            if (m.Character.Level < AppConfiguration.Instance.Expedition.Create.Level)
            {
                connection.ActiveChar.SendErrorMessage(ErrorMessageType.ExpeditionCreateLevel);
                return;
            }
            if (m.Character.Expedition != null)
            {
                connection.ActiveChar.SendErrorMessage(ErrorMessageType.ExpeditionCreateMemberExpedition);
                return;
            }
            if (m.Character.Faction.MotherId != owner.Faction.MotherId)
            {
                connection.ActiveChar.SendErrorMessage(ErrorMessageType.ExpeditionCreateFaction);
                return;
            }
            if (RejoinWaits.Instance.Holds(m.Character, RejoinKind.Guild, owner))
                return;
            validMembers.Add(m);
        }

        if (validMembers.Count < AppConfiguration.Instance.Expedition.Create.PartyMemberCount)
        {
            connection.ActiveChar.SendErrorMessage(ErrorMessageType.ExpeditionCreateMember);
            return;
        }

        if (owner.Money < AppConfiguration.Instance.Expedition.Create.Cost)
        {
            connection.ActiveChar.SendErrorMessage(ErrorMessageType.ExpeditionCreateMoney);
            return;
        }

        owner.Money -= AppConfiguration.Instance.Expedition.Create.Cost;
        owner.SendPacket(
            new SCItemTaskSuccessPacket(
                ItemTaskType.ExpeditionCreation,
                [
                    new MoneyChange(-AppConfiguration.Instance.Expedition.Create.Cost)
                ],
                [])
        );
        // -----------------

        var expedition = Create(name, owner);
        _expeditions[expedition.Id] = expedition;

        owner.Expedition = expedition;

        if (AppConfiguration.Instance.Expedition is not { SendCreated: false })
        {
            owner.SendPacket(
                new SCFactionCreatedPacket(expedition, owner.ObjId, validMembers.Where(m => m.Character.Id != owner.Id)
                    .Take(SCFactionCreatedPacket.MaxMembers).Select(m => (m.Character.ObjId, m.Character.Id, m.Character.Name)).ToArray())
            );
        }

        worldManager.BroadcastPacketToServer(new SCSystemFactionListPacket(expedition));
        owner.BroadcastPacket(
            new SCUnitExpeditionChangedPacket(owner.ObjId, owner.Id, "", owner.Name, 0, (uint)expedition.Id, false),
            true
        );

        chatManager.GetGuildChat(expedition).JoinChannel(owner);
        AchievementManager.Instance.ReportEnrollment(owner, CharRecordKind.EnrollGuild);
        GroupLevelBuffs.Refresh(owner);
        // owner.Save(); // Moved to SaveMananger

        foreach (var m in validMembers)
        {
            if (m.Character.Id == owner.Id)
                continue;

            var invited = m.Character;
            var newMember = GetMemberFromCharacter(expedition, invited, false);

            invited.Expedition = expedition;
            expedition.AddMember(newMember);
            ExpeditionBoard.Instance.ForgetCharacter(invited.Id);
            AchievementManager.Instance.ReportEnrollment(invited, CharRecordKind.EnrollGuild);
            GroupLevelBuffs.Refresh(invited);

            invited.BroadcastPacket(
                new SCUnitExpeditionChangedPacket(invited.ObjId, invited.Id, "", invited.Name, 0, (uint)expedition.Id, false),
                true);
            chatManager.GetGuildChat(expedition).JoinChannel(invited);
            // invited.Save(); // Moved to SaveMananger
        }

        ExpeditionBoard.Instance.ForgetCharacter(owner.Id);

        // Everyone gets the list once all founders are on it
        foreach (var m in validMembers)
            SendExpeditionInfo(m.Character);

        Save(expedition);
    }

    public void Invite(GameConnection connection, string invitedName)
    {
        var inviter = connection.ActiveChar;

        var inviterMember = inviter.Expedition?.GetMember(inviter);
        if (inviterMember == null || inviter.Expedition.GetPolicyByRole(inviterMember.Role) is not { Invite: true })
            return;

        var invited = worldManager.GetCharacter(invitedName);
        if (invited == null)
        {
            inviter.SendErrorMessage(ErrorMessageType.TeamInviteeOffline);
            return;
        }
        if (invited.Expedition != null)
        {
            inviter.SendErrorMessage(ErrorMessageType.ExpeditionOtherExpedition);
            return;
        }
        if (invited.Faction?.MotherId != inviter.Faction?.MotherId)
        {
            inviter.SendErrorMessage(ErrorMessageType.ExpeditionBadFaction);
            return;
        }
        if (GetJoinObstacle(inviter.Expedition) is { } obstacle)
        {
            inviter.SendErrorMessage(obstacle);
            return;
        }
        if (RejoinWaits.Instance.Holds(invited, RejoinKind.Guild, inviter))
            return;

        _invitations[invited.Id] = inviter.Expedition.Id;
        invited.SendPacket(
            new SCExpeditionInvitationPacket(inviter.Id, inviter.Name, (uint)inviter.Expedition.Id,
                inviter.Expedition.Name)
        );
    }

    public void ReplyInvite(GameConnection connection, FactionsEnum id1, uint id2, bool reply)
    {
        var invited = connection.ActiveChar;
        if (!_invitations.TryRemove(invited.Id, out var invitedTo) || !reply || invitedTo != id1 || invited.Expedition != null)
            return;

        if (GetExpedition(id1) is { isDisbanded: false } expedition && Join(expedition, invited, invited) is { } error)
            invited.SendErrorMessage(error);
    }

    /// <summary>
    /// The side that a faction belongs to, which is the same for a race, its nations and its guilds
    /// </summary>
    public static uint SideOf(SystemFaction faction) =>
        faction == null ? 0 : (uint)(faction.MotherId != FactionsEnum.Invalid ? faction.MotherId : faction.Id);

    public static uint SideOf(FactionsEnum factionId) =>
        FactionManager.TryGetInstance(out var factions) && factions.GetFaction(factionId) is { } faction ? SideOf(faction) : (uint)factionId;

    /// <returns>Why the guild cannot take anybody in now, null when it can</returns>
    private static ErrorMessageType? GetJoinObstacle(Expedition expedition)
    {
        if (expedition.War != null)
            return ErrorMessageType.ExpeditionBadStatus;
        var limit = GroupLevelGameData.Instance.GetExpeditionLevel(expedition.Progress.Level)?.MemberLimit ?? 100;
        return expedition.Members.Count >= limit ? ErrorMessageType.ExpeditionMemberLimit : null;
    }

    /// <summary>
    /// Makes a character who is online a member
    /// </summary>
    /// <param name="expedition"></param>
    /// <param name="invited">The new member</param>
    /// <param name="informed">Who is told when the character has to wait after leaving another guild</param>
    /// <returns>Why it did not work, null when the character is a member now</returns>
    internal ErrorMessageType? Join(Expedition expedition, Character invited, Character informed)
    {
        if (invited.Expedition != null || GetExpeditionOfCharacter(invited.Id) != 0)
            return ErrorMessageType.ExpeditionOtherExpedition;
        if (GetJoinObstacle(expedition) is { } obstacle)
            return obstacle;
        if (SideOf(expedition.MotherId) != SideOf(invited.Faction))
            return ErrorMessageType.ExpeditionBadFaction;
        if (RejoinWaits.Instance.Holds(invited, RejoinKind.Guild, informed))
            return ErrorMessageType.ExpeditionBadStatus;

        var newMember = GetMemberFromCharacter(expedition, invited, false);

        invited.Expedition = expedition;
        expedition.AddMember(newMember);
        ExpeditionBoard.Instance.ForgetCharacter(invited.Id);
        AchievementManager.Instance.ReportEnrollment(invited, CharRecordKind.EnrollGuild);

        invited.BroadcastPacket(
            new SCUnitExpeditionChangedPacket(invited.ObjId, invited.Id, "", invited.Name, 0, (uint)expedition.Id, false),
            true);
        SendExpeditionInfo(invited);
        expedition.OnCharacterLogin(invited);
        Save(expedition);
        // invited.Save(); // Moved to SaveMananger
        return null;
    }

    /// <summary>
    /// Makes an applicant who is offline a member
    /// </summary>
    /// <returns>Why it did not work, null when the applicant is a member now</returns>
    internal ErrorMessageType? JoinOffline(Expedition expedition, ExpeditionApplication application)
    {
        if (GetExpeditionOfCharacter(application.CharacterId) != 0)
            return ErrorMessageType.ExpeditionOtherExpedition;
        if (GetJoinObstacle(expedition) is { } obstacle)
            return obstacle;
        if (SideOf(expedition.MotherId) != application.Side)
            return ErrorMessageType.ExpeditionBadFaction;
        if (RejoinWaits.Instance.GetRemaining(application.CharacterId, RejoinKind.Guild, DateTime.UtcNow) > TimeSpan.Zero)
            return ErrorMessageType.ExpeditionBadStatus;

        using (var connection = MySQL.CreateConnection())
        {
            using var command = connection.CreateCommand();
            command.CommandText = "UPDATE characters SET expedition_id = @expedition_id WHERE id = @id AND expedition_id = 0 AND deleted = 0";
            command.Parameters.AddWithValue("@expedition_id", (uint)expedition.Id);
            command.Parameters.AddWithValue("@id", application.CharacterId);
            // Such a character is gone or in another guild
            if (command.ExecuteNonQuery() != 1)
                return ErrorMessageType.ExpeditionOtherExpedition;
        }

        var member = new ExpeditionMember
        {
            ExpeditionId = expedition.Id,
            CharacterId = application.CharacterId,
            Name = application.Name,
            Level = application.Level,
            HeirLevel = application.HeirLevel,
            Memo = "",
            LastWorldLeaveTime = application.AppliedAt
        };
        expedition.AddMember(member);
        ExpeditionBoard.Instance.ForgetCharacter(application.CharacterId);
        Save(expedition);

        foreach (var other in expedition.GetMembers())
            if (worldManager.GetCharacterById(other.CharacterId) is { } online)
                SendExpeditionInfo(online);
        return null;
    }

    /// <summary>
    /// The member lists decide which guild a character is in. A character who was taken in or expelled
    /// while standing in the character selection still has the old guild.
    /// </summary>
    public void Reconcile(Character character)
    {
        var listed = GetExpedition(GetExpeditionOfCharacter(character.Id));
        if (ReferenceEquals(character.Expedition, listed))
            return;

        Logger.Info($"{character.Name} ({character.Id}) was in guild {character.Expedition?.Name ?? "none"} and is listed in {listed?.Name ?? "none"}");
        character.Expedition = listed;
    }

    /// <summary>
    /// The message that the leader writes for the members
    /// </summary>
    public static void SetMessage(Character character, uint expeditionId, string title, string content)
    {
        if (!IsLeaderOf(character, expeditionId) || title == null || content == null || title.Length > 100 || content.Length > 1000)
            return;

        character.Expedition.MessageTitle = title;
        character.Expedition.MessageContent = content;
        Save(character.Expedition);
        character.Expedition.SendDescription();
    }

    public static void SetInterest(Character character, uint expeditionId, short interest)
    {
        if (!IsLeaderOf(character, expeditionId))
            return;

        character.Expedition.Interest = (short)(interest & ExpeditionBoardRules.InterestBits);
        Save(character.Expedition);
        character.Expedition.SendDescription();
    }

    private static bool IsLeaderOf(Character character, uint expeditionId)
    {
        if (character?.Expedition == null || (uint)character.Expedition.Id != expeditionId)
            return false;
        if (character.Expedition.OwnerId == character.Id)
            return true;

        character.SendErrorMessage(ErrorMessageType.OnlyExpeditionOwner);
        return false;
    }

    public void ChangeExpeditionRolePolicy(GameConnection connection, ExpeditionRolePolicy policy)
    {
        // Only the leader hands out rights, or an officer could take more than the own ones
        if (!IsLeaderOf(connection.ActiveChar, (uint)policy.ExpeditionId))
            return;

        var expedition = connection.ActiveChar.Expedition;
        var currentPolicy = expedition.GetPolicyByRole(policy.Role);
        if (currentPolicy == null)
            return;

        currentPolicy.Name = policy.Name;
        currentPolicy.DominionDeclare = policy.DominionDeclare;
        currentPolicy.Invite = policy.Invite;
        currentPolicy.JoinSiege = policy.JoinSiege;
        currentPolicy.Promote = policy.Promote;
        currentPolicy.Expel = policy.Expel;
        currentPolicy.Dismiss = policy.Dismiss;
        currentPolicy.Chat = policy.Chat;
        currentPolicy.ManagerChat = policy.ManagerChat;
        currentPolicy.SiegeMaster = policy.SiegeMaster;

        expedition.SendPacket(new SCExpeditionRolePolicyChangedPacket(policy, true));
        Save(expedition);
    }

    /// <summary>
    /// A player leaves the guild. The leader has to hand it over or disband it first.
    /// </summary>
    public static void LeaveByChoice(Character character)
    {
        if (character?.Expedition is not { } expedition)
            return;

        if (expedition.OwnerId == character.Id)
        {
            character.SendErrorMessage(ErrorMessageType.ExpeditionOwnerCannotLeave);
            return;
        }

        if (expedition.War != null)
        {
            character.SendMessage("You cannot leave the guild during a war.");
            return;
        }

        Leave(character);
        if (!BotManager.IsBot(character))
            RejoinWaits.Instance.Start(character.Id, RejoinKind.Guild);
    }

    /// <summary>
    /// Removes a character from their Guild
    /// </summary>
    /// <param name="character"></param>
    public static void Leave(Character character)
    {
        var expedition = character.Expedition;
        if (expedition == null) return;

        expedition.RemoveMember(expedition.GetMember(character));
        var changedPacket = new SCUnitExpeditionChangedPacket(
            character.ObjId,
            character.Id,
            "",
            character.Name,
            (uint)expedition.Id,
            0,
            false
        );
        character.Expedition = null;
        GroupLevelBuffs.Refresh(character);
        character.BroadcastPacket(changedPacket, true);
        expedition.SendPacket(changedPacket);
        if (expedition.OwnerId == character.Id)
            PassLeadership(expedition);
        Save(expedition);
    }

    /// <summary>
    /// A guild whose leader is gone gets the member with the highest role as the new one. Without members it is disbanded.
    /// </summary>
    private static void PassLeadership(Expedition expedition)
    {
        var heir = expedition.GetMembers().OrderByDescending(member => member.Role).ThenByDescending(member => member.ContributionPoint).FirstOrDefault();
        if (heir == null)
        {
            Forget(expedition);
            return;
        }

        var oldOwnerId = expedition.OwnerId;
        heir.Role = 255;
        expedition.OwnerId = heir.CharacterId;
        expedition.OwnerName = heir.Name;
        expedition.SendPacket(new SCExpeditionOwnerChangedPacket(oldOwnerId, heir.CharacterId, heir.Name));
        expedition.SendPacket(new SCExpeditionRoleChangedPacket(heir.CharacterId, heir.Role, heir.Name));
        GroupLevelBuffs.Refresh(WorldManager.Instance.GetCharacterById(heir.CharacterId));
    }

    private static void Forget(Expedition expedition)
    {
        ExpeditionWars.Instance.ForgetExpedition(expedition);
        ExpeditionBoard.Instance.ForgetExpedition((uint)expedition.Id);
        expedition.Name = "$deleted-guild-" + expedition.Id;
        expedition.OwnerId = 0;
        expedition.isDisbanded = true;
    }

    public void Kick(GameConnection connection, uint kickedId)
    {
        var character = connection.ActiveChar;
        var expedition = character.Expedition;

        var characterMember = expedition?.GetMember(character);
        if (characterMember == null || !expedition.GetPolicyByRole(characterMember.Role).Expel)
            return;

        var kicked = expedition.GetMember(kickedId);
        if (kicked == null || kicked.Role >= characterMember.Role)
            return;

        if (expedition.War != null)
        {
            character.SendMessage("Nobody can be expelled during a war.");
            return;
        }

        expedition.RemoveMember(kicked);

        var kickedChar = worldManager.GetCharacterById(kickedId);

        var changedPacket = new SCUnitExpeditionChangedPacket(kickedChar?.ObjId ?? 0,
            kicked.CharacterId, character.Name, kicked.Name, (uint)expedition.Id, 0, true);

        if (kickedChar is not null)
        {
            kickedChar.Expedition = null;
            GroupLevelBuffs.Refresh(kickedChar);
            kickedChar.BroadcastPacket(changedPacket, true);
        }
        expedition.SendPacket(changedPacket);

        Save(expedition);
        if (kickedChar == null || !BotManager.IsBot(kickedChar))
            RejoinWaits.Instance.Start(kickedId, RejoinKind.Guild);
    }

    public static void ChangeMemberRole(GameConnection connection, byte newRole, uint changedId)
    {
        var character = connection.ActiveChar;
        var expedition = character.Expedition;

        var changerMember = expedition?.GetMember(character);
        if (changerMember == null ||
            changerMember.Role <= newRole ||
            expedition.GetPolicyByRole(newRole) == null ||
            !expedition.GetPolicyByRole(changerMember.Role).Promote)
            return;

        var changedMember = expedition.GetMember(changedId);
        if (changedMember == null || changedMember.Role >= changerMember.Role)
            return;

        changedMember.Role = newRole;
        expedition.SendPacket(
            new SCExpeditionRoleChangedPacket(changedMember.CharacterId, changedMember.Role, changedMember.Name)
        );
        Save(expedition);
    }

    public static void ChangeOwner(GameConnection connection, uint newOwnerId)
    {
        var owner = connection.ActiveChar;
        var expedition = owner.Expedition;

        var ownerMember = expedition?.GetMember(owner);
        if (ownerMember == null || ownerMember.Role != 255)
            return;

        var newOwnerMember = expedition.GetMember(newOwnerId);
        if (newOwnerMember == null || newOwnerId == owner.Id) return;

        newOwnerMember.Role = 255;
        ownerMember.Role = 0;

        expedition.OwnerId = newOwnerId;
        expedition.OwnerName = newOwnerMember.Name;

        expedition.SendPacket(
            new SCExpeditionOwnerChangedPacket(
                ownerMember.CharacterId,
                newOwnerMember.CharacterId,
                newOwnerMember.Name
            )
        );
        expedition.SendPacket(
            new SCExpeditionRoleChangedPacket(ownerMember.CharacterId, ownerMember.Role, ownerMember.Name)
        );
        expedition.SendPacket(
            new SCExpeditionRoleChangedPacket(newOwnerMember.CharacterId, newOwnerMember.Role, newOwnerMember.Name)
        );
        Save(expedition);

        // One of the daily missions is only for the leader
        GroupLevelBuffs.Refresh(owner);
        GroupLevelBuffs.Refresh(WorldManager.Instance.GetCharacterById(newOwnerId));
    }

    public bool Disband(Character owner)
    {
        var guild = owner.Expedition;
        if (guild == null)
        {
            // Error, not in a guild
            owner.SendErrorMessage(ErrorMessageType.OnlyExpeditionMember);
            return false;
        }
        if (guild.OwnerId != owner.Id)
        {
            // Error, only guild owner can disband
            owner.SendErrorMessage(ErrorMessageType.OnlyExpeditionOwner);
            return false;
        }
        if (guild.War != null)
        {
            owner.SendMessage("You cannot disband the guild during a war.");
            return false;
        }
        guild.SendPacket(new SCExpeditionDismissedPacket((uint)guild.Id, true));
        foreach (var member in guild.GetMembers())
        {
            var c = worldManager.GetCharacterById(member.CharacterId);
            if (c != null)
            {
                c.Expedition = null;
                GroupLevelBuffs.Refresh(c);
                // Players nearby would see the name of the guild until they meet the character again
                c.BroadcastPacket(new SCUnitExpeditionChangedPacket(c.ObjId, c.Id, "", c.Name, (uint)guild.Id, 0, false), false);
            }
            guild.RemoveMember(member);
        }
        Forget(guild);
        Save(guild);
        if (!BotManager.IsBot(owner))
            RejoinWaits.Instance.Start(owner.Id, RejoinKind.Guild);
        return true;
    }

    public static void SendExpeditionInfo(Character character)
    {
        var members = character.Expedition.GetMembers();
        var id = character.Expedition.Id;

        character.SendPacket(new SCExpeditionRolePolicyListPacket(character.Expedition.Policies));

        for (var i = 0; i < members.Length; i += 20)
        {
            var block = members.Skip(i).Take(20).ToList();
            character.SendPacket(new SCExpeditionMemberListPacket((uint)id, block));
        }

        character.SendPacket(new SCExpeditionMemberListEndPacket((uint)members.Length, (uint)id));
        SendExpeditionDescription(character);
    }

    public static void SendExpeditionDescription(Character character)
    {
        if (character?.Expedition is { } expedition && AppConfiguration.Instance.Expedition is not { SendDescription: false })
            character.SendPacket(new SCExpeditionDescReceivedPacket(expedition));
    }

    public static void Save(Expedition expedition)
    {
        using (var connection = MySQL.CreateConnection())
        using (var transaction = connection.BeginTransaction())
        {
            expedition.Save(connection, transaction);
            transaction.Commit();
        }
    }

    /// <summary>
    /// Saves the levels and the experience that changed since the last call
    /// </summary>
    /// <returns>How many guilds were saved</returns>
    public int SaveProgress(MySqlConnection connection, MySqlTransaction transaction) =>
        _expeditions?.Values.ToArray().Count(expedition => expedition.SaveProgress(connection, transaction)) ?? 0;

    public static ExpeditionMember GetMemberFromCharacter(Expedition expedition, Character character, bool owner)
    {
        var member = new ExpeditionMember
        {
            IsOnline = true,
            Name = character.Name,
            Level = character.Level,
            Role = (byte)(owner ? 255 : 0),
            Memo = "",
            Position = new Vector3(character.Transform.World.Position.X, character.Transform.World.Position.Y, character.Transform.World.Position.Z),
            ZoneId = character.Transform.ZoneId,
            Abilities = [(byte)character.Ability1, (byte)character.Ability2, (byte)character.Ability3],
            ExpeditionId = expedition.Id,
            CharacterId = character.Id,
            LastWorldLeaveTime = DateTime.UtcNow
        };

        return member;
    }

    public void SendExpeditions(Character character)
    {
        var expeditions = _expeditions.Values.Where(expedition => !expedition.isDisbanded).ToArray();
        if (expeditions.Length > 0)
        {
            var dividedArrays = Helpers.SplitArray(expeditions, 20); // Разделяем массив на массивы по 20 значений
            foreach (SystemFaction[] expedition in dividedArrays)
                character.SendPacket(new SCSystemFactionListPacket(expedition));
        }

        character.SendPacket(new SCExpeditionRolePolicyListPacket([]));
    }
    
    public void SendExpeditionProtect(GameConnection connection)
    {
        if (connection.ActiveChar is { Expedition: not null })
        {
            connection.ActiveChar.SendPacket(new SCProtectFactionPacket(1, connection.ActiveChar.Expedition.ProtectTime));
        }
        else
        {
            connection.SendPacket(new SCProtectFactionPacket(1, DateTime.MinValue));
        }
    }
    
    public FactionsEnum GetExpeditionOfCharacter(uint characterId)
    {
        return _expeditions.Values.FirstOrDefault(guild => guild.GetMember(characterId) != null)?.Id ?? 0;
    }
}
