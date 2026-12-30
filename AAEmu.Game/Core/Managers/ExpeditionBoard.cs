using AAEmu.Commons.Utils;
using AAEmu.Commons.Utils.DB;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.GameData;
using AAEmu.Game.Models;
using AAEmu.Game.Models.Game;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Expeditions;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Actions;
using AAEmu.Game.Models.StaticValues;

using NLog;

namespace AAEmu.Game.Core.Managers;

/// <summary>
/// The recruitment board. Guilds put up notices, players apply and the guild takes them in or turns them down.
/// </summary>
public class ExpeditionBoard : Singleton<ExpeditionBoard>
{
    // Numbers of the settings in content_configs
    private const uint ShortDaysSetting = 106;
    private const uint LongDaysSetting = 107;
    private const uint MaxApplicationsSetting = 108;
    private const uint ShortFeeSetting = 110;
    private const uint LongFeeSetting = 111;

    private static Logger Logger { get; } = LogManager.GetCurrentClassLogger();

    private readonly Lock _lock = new();
    private readonly Dictionary<uint, ExpeditionNotice> _notices = [];
    private readonly Dictionary<(uint ExpeditionId, uint CharacterId), ExpeditionApplication> _applications = [];

    public static bool Enabled => AppConfiguration.Instance.ExtraFeatures.GuildRecruitment;
    private static int MaxApplications => (int)GroupLevelGameData.Instance.GetSetting(MaxApplicationsSetting, 5);

    /// <summary>Tests replace this to do without a database</summary>
    internal Action<string, (string Name, object Value)[]> Run { get; set; } = RunInDatabase;

    /// <summary>Finds a guild that still exists</summary>
    internal Func<uint, Expedition> FindExpedition { get; set; } = id => ExpeditionManager.Instance.GetExpedition((FactionsEnum)id) is { isDisbanded: false } expedition ? expedition : null;

    public void Load()
    {
        lock (_lock)
        {
            _notices.Clear();
            _applications.Clear();
            using var connection = MySQL.CreateConnection();
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "SELECT * FROM expedition_recruitments";
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    var notice = new ExpeditionNotice(reader.GetUInt32("expedition_id"), reader.GetInt16("interest"), reader.GetString("introduction"),
                        reader.GetDateTime("created_at"), reader.GetDateTime("expires_at"));
                    _notices[notice.ExpeditionId] = notice;
                }
            }

            using (var command = connection.CreateCommand())
            {
                command.CommandText = "SELECT * FROM expedition_applications";
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    var application = new ExpeditionApplication(reader.GetUInt32("expedition_id"), reader.GetUInt32("character_id"), reader.GetString("name"),
                        reader.GetByte("level"), reader.GetByte("heir_level"), reader.GetUInt32("side"), reader.GetString("memo"), reader.GetDateTime("applied_at"));
                    _applications[(application.ExpeditionId, application.CharacterId)] = application;
                }
            }
        }
    }

    public ExpeditionNotice GetNotice(uint expeditionId, DateTime now)
    {
        lock (_lock)
            return _notices.TryGetValue(expeditionId, out var notice) && notice.ExpiresAt > now ? notice : null;
    }

    public List<ExpeditionNotice> GetNotices(DateTime now)
    {
        lock (_lock)
            return _notices.Values.Where(notice => notice.ExpiresAt > now).ToList();
    }

    public List<ExpeditionApplication> GetApplications(uint expeditionId)
    {
        lock (_lock)
            return _applications.Values.Where(application => application.ExpeditionId == expeditionId).OrderBy(application => application.AppliedAt).ToList();
    }

    /// <summary>
    /// The board as this player sees it, with the guilds of the own side
    /// </summary>
    internal (int Total, int Page, List<ExpeditionBoardRow> Rows) Search(uint characterId, uint side, ExpeditionBoardQuery query, DateTime now)
    {
        lock (_lock)
        {
            var rows = _notices.Values.Where(notice => notice.ExpiresAt > now)
                .Select(notice => (Notice: notice, Expedition: FindExpedition(notice.ExpeditionId)))
                .Where(row => row.Expedition != null && ExpeditionManager.SideOf(row.Expedition.MotherId) == side)
                .Select(row => new ExpeditionBoardRow(row.Notice.ExpeditionId, row.Expedition.Name, (int)row.Expedition.Progress.Level, row.Expedition.OwnerName,
                    row.Notice.Introduction, row.Notice.CreatedAt, row.Notice.ExpiresAt, row.Notice.Interest, row.Expedition.Members.Count,
                    _applications.ContainsKey((row.Notice.ExpeditionId, characterId))));
            return ExpeditionBoardRules.Search(rows, query);
        }
    }

    public void SendBoard(Character character, ExpeditionBoardQuery query)
    {
        if (!Enabled || character == null)
            return;

        var (total, page, rows) = Search(character.Id, ExpeditionManager.SideOf(character.Faction), query, DateTime.UtcNow);
        int applications;
        lock (_lock)
            applications = _applications.Keys.Count(key => key.CharacterId == character.Id);
        character.SendPacket(new SCExpeditionRecruitmentsGetPacket(total, page, rows, applications));
    }

    /// <summary>
    /// The leader pays for a notice, which stays for 3 or 9 days
    /// </summary>
    public void AddNotice(Character character, int interest, int days, string introduction)
    {
        if (!Enabled || !IsLeader(character))
            return;

        var data = GroupLevelGameData.Instance;
        var fee = days == data.GetSetting(ShortDaysSetting, 3) ? data.GetSetting(ShortFeeSetting, 100000)
            : days == data.GetSetting(LongDaysSetting, 9) ? data.GetSetting(LongFeeSetting, 200000) : -1;
        if (fee < 0 || !ExpeditionBoardRules.IsText(introduction))
        {
            Logger.Warn($"{character.Name} ({character.Id}) asked for a guild notice of {days} days with {introduction?.Length} letters, which the client does not offer");
            return;
        }

        if (character.Money < fee || !character.SubtractMoney(SlotType.Inventory, (int)fee, ItemTaskType.ExpeditionCreation))
        {
            character.SendErrorMessage(ErrorMessageType.NotEnoughMoney);
            return;
        }

        PutNotice(character.Expedition, interest, days, introduction);
        character.SendPacket(new SCExpeditionRecruitmentAddPacket());
    }

    internal void PutNotice(Expedition expedition, int interest, int days, string introduction)
    {
        var now = DateTime.UtcNow;
        var notice = new ExpeditionNotice((uint)expedition.Id, (short)(interest & ExpeditionBoardRules.InterestBits), introduction, now, now.AddDays(days));
        lock (_lock)
        {
            Run("REPLACE INTO expedition_recruitments(`expedition_id`, `interest`, `introduction`, `created_at`, `expires_at`) VALUES (@expedition_id, @interest, @introduction, @created_at, @expires_at)",
            [
                ("@expedition_id", notice.ExpeditionId), ("@interest", notice.Interest), ("@introduction", notice.Introduction),
                ("@created_at", notice.CreatedAt), ("@expires_at", notice.ExpiresAt)
            ]);
            _notices[notice.ExpeditionId] = notice;
        }

        Logger.Info($"[GUILD] {expedition.Name} looks for members for {days} days");
    }

    /// <summary>
    /// Takes the notice down. Applications that are already there stay valid.
    /// </summary>
    public void RemoveNotice(Character character)
    {
        if (!Enabled || !IsLeader(character))
            return;

        RemoveNotice((uint)character.Expedition.Id);
        character.SendPacket(new SCExpeditionRecruitmentDeletePacket());
    }

    private void RemoveNotice(uint expeditionId)
    {
        lock (_lock)
        {
            if (_notices.Remove(expeditionId))
                Run("DELETE FROM expedition_recruitments WHERE `expedition_id` = @expedition_id", [("@expedition_id", expeditionId)]);
        }
    }

    public void SendApplicants(Character character)
    {
        if (!Enabled || !CanDecide(character))
            return;

        // An applicant who is online is shown with the current level
        var applications = GetApplications((uint)character.Expedition.Id)
            .Select(application => WorldManager.Instance.GetCharacterById(application.CharacterId) is { } applicant
                ? application with { Name = applicant.Name, Level = applicant.Level, HeirLevel = applicant.HeirLevel }
                : application).ToList();
        character.SendPacket(new SCExpeditionApplicantsGetPacket((uint)character.Expedition.Id, applications));
    }

    /// <returns>Whether the application was sent</returns>
    public bool Apply(Character character, uint expeditionId, string memo)
    {
        if (!Enabled || character == null)
            return false;

        if (character.Expedition != null)
        {
            character.SendErrorMessage(ErrorMessageType.ExpeditionAlreadyMember);
            return false;
        }

        if (RejoinWaits.Instance.Holds(character, RejoinKind.Guild, character) || !ExpeditionBoardRules.IsText(memo))
            return false;

        var now = DateTime.UtcNow;
        var expedition = FindExpedition(expeditionId);
        if (expedition == null || GetNotice(expeditionId, now) == null)
        {
            character.SendMessage("This guild is not looking for members anymore.");
            return false;
        }

        if (ExpeditionManager.SideOf(expedition.MotherId) != ExpeditionManager.SideOf(character.Faction))
        {
            character.SendErrorMessage(ErrorMessageType.ExpeditionBadFaction);
            return false;
        }

        var application = new ExpeditionApplication(expeditionId, character.Id, character.Name, character.Level, character.HeirLevel,
            ExpeditionManager.SideOf(character.Faction), memo, now);
        lock (_lock)
        {
            if (_applications.ContainsKey((expeditionId, character.Id)))
                return false;
            if (_applications.Keys.Count(key => key.CharacterId == character.Id) >= MaxApplications)
            {
                character.SendMessage($"You can only apply to {MaxApplications} guilds at the same time.");
                return false;
            }

            Run("""
                INSERT INTO expedition_applications(`expedition_id`, `character_id`, `name`, `level`, `heir_level`, `side`, `memo`, `applied_at`)
                VALUES (@expedition_id, @character_id, @name, @level, @heir_level, @side, @memo, @applied_at)
                """,
            [
                ("@expedition_id", expeditionId), ("@character_id", character.Id), ("@name", application.Name), ("@level", application.Level),
                ("@heir_level", application.HeirLevel), ("@side", application.Side), ("@memo", memo), ("@applied_at", now)
            ]);
            _applications.Add((expeditionId, character.Id), application);
        }

        character.SendPacket(new SCExpeditionApplicantAddPacket(expeditionId));
        WorldManager.Instance.GetCharacterById(expedition.OwnerId)?.SendMessage($"{character.Name} (level {character.Level}) has applied to your guild.");
        return true;
    }

    public void Withdraw(Character character, uint expeditionId)
    {
        if (!Enabled || character == null || !RemoveApplication(expeditionId, character.Id))
            return;

        character.SendPacket(new SCExpeditionApplicantDeletePacket(expeditionId));
    }

    public void Accept(Character character, IEnumerable<uint> characterIds)
    {
        if (!Enabled || !CanDecide(character))
            return;

        var expedition = character.Expedition;
        foreach (var characterId in characterIds.Distinct())
        {
            ExpeditionApplication application;
            lock (_lock)
                application = _applications.GetValueOrDefault(((uint)expedition.Id, characterId));
            if (application == null)
                continue;

            var applicant = WorldManager.Instance.GetCharacterById(characterId);
            var error = applicant != null
                ? ExpeditionManager.Instance.Join(expedition, applicant, character)
                : ExpeditionManager.Instance.JoinOffline(expedition, application);
            if (error is { } reason)
            {
                character.SendErrorMessage(reason);
                if (reason != ErrorMessageType.ExpeditionOtherExpedition)
                    continue;

                // This one found another guild in the meantime
                RemoveApplication(application.ExpeditionId, characterId);
                character.SendPacket(new SCExpeditionApplicantRejectPacket(characterId));
                continue;
            }

            character.SendPacket(new SCExpeditionApplicantAcceptPacket(characterId));
            applicant?.SendPacket(new SCExpeditionApplicantResultPacket(true, expedition.Name));
            Logger.Info($"[GUILD] {character.Name} took {application.Name} into {expedition.Name}");
        }
    }

    public void Reject(Character character, IEnumerable<uint> characterIds)
    {
        if (!Enabled || !CanDecide(character))
            return;

        foreach (var characterId in characterIds.Distinct())
        {
            if (!RemoveApplication((uint)character.Expedition.Id, characterId))
                continue;
            character.SendPacket(new SCExpeditionApplicantRejectPacket(characterId));
            WorldManager.Instance.GetCharacterById(characterId)?.SendPacket(new SCExpeditionApplicantResultPacket(false, character.Expedition.Name));
        }
    }

    /// <summary>
    /// Has to be called when a character joins a guild or is deleted
    /// </summary>
    public void ForgetCharacter(uint characterId)
    {
        lock (_lock)
        {
            var keys = _applications.Keys.Where(key => key.CharacterId == characterId).ToList();
            if (keys.Count == 0)
                return;
            Run("DELETE FROM expedition_applications WHERE `character_id` = @character_id", [("@character_id", characterId)]);
            keys.ForEach(key => _applications.Remove(key));
        }
    }

    /// <summary>
    /// Has to be called when a guild is gone, because its number can be given to a new guild
    /// </summary>
    public void ForgetExpedition(uint expeditionId)
    {
        RemoveNotice(expeditionId);
        lock (_lock)
        {
            var keys = _applications.Keys.Where(key => key.ExpeditionId == expeditionId).ToList();
            if (keys.Count == 0)
                return;
            Run("DELETE FROM expedition_applications WHERE `expedition_id` = @expedition_id", [("@expedition_id", expeditionId)]);
            keys.ForEach(key => _applications.Remove(key));
        }
    }

    private bool RemoveApplication(uint expeditionId, uint characterId)
    {
        lock (_lock)
        {
            if (!_applications.ContainsKey((expeditionId, characterId)))
                return false;
            Run("DELETE FROM expedition_applications WHERE `expedition_id` = @expedition_id AND `character_id` = @character_id",
                [("@expedition_id", expeditionId), ("@character_id", characterId)]);
            return _applications.Remove((expeditionId, characterId));
        }
    }

    private static bool IsLeader(Character character)
    {
        if (character?.Expedition == null)
            return false;
        if (character.Expedition.OwnerId == character.Id)
            return true;

        character.SendErrorMessage(ErrorMessageType.OnlyExpeditionOwner);
        return false;
    }

    private static bool CanDecide(Character character) =>
        character?.Expedition is { isDisbanded: false } expedition && expedition.GetMember(character) is { } member &&
        (expedition.OwnerId == character.Id || expedition.GetPolicyByRole(member.Role) is { Invite: true });

    private static void RunInDatabase(string query, (string Name, object Value)[] values)
    {
        using var connection = MySQL.CreateConnection();
        using var command = connection.CreateCommand();
        command.CommandText = query;
        foreach (var (name, value) in values)
            command.Parameters.AddWithValue(name, value);
        command.ExecuteNonQuery();
    }
}
