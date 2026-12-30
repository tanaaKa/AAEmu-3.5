using AAEmu.Commons.Utils;
using AAEmu.Commons.Utils.DB;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.GameData;
using AAEmu.Game.Models;
using AAEmu.Game.Models.Game;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Expeditions;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Actions;
using AAEmu.Game.Models.Game.Mails;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Units;
using AAEmu.Game.Models.StaticValues;

using NLog;

namespace AAEmu.Game.Core.Managers;

/// <summary>
/// Wars between two guilds. For one hour their members may attack each other, no matter which side they belong to.
/// </summary>
public class ExpeditionWars : Singleton<ExpeditionWars>
{
    /// <summary>Guilds below this level take no part in wars</summary>
    public const uint MinLevel = 3;

    /// <summary>After this many wars by the same guild on one day the attacked guild is safe for a while</summary>
    public const int WarsUntilProtection = 3;

    // Numbers of the settings in content_configs
    private const uint FeeSetting = 94;
    private const uint DurationSetting = 96;
    private const uint ProtectionSetting = 97;
    private const uint WinnerItemSetting = 122;
    private const uint LoserItemSetting = 123;
    private const uint WinnerCountSetting = 124;
    private const uint LoserCountSetting = 125;

    // Mirage Isle and Mistmerrow
    private static readonly HashSet<uint> s_peacefulZoneGroups = [49, 78];

    private static Logger Logger { get; } = LogManager.GetCurrentClassLogger();
    private static int s_running;

    private readonly Lock _lock = new();
    private readonly List<ExpeditionWar> _wars = [];

    public static bool Enabled => AppConfiguration.Instance.ExtraFeatures.GuildWars;

    /// <summary>Tests replace these to do without a database</summary>
    internal Action<ExpeditionWar> Store { get; set; } = StoreInDatabase;
    internal Action<Expedition> StoreExpedition { get; set; } = ExpeditionManager.Save;

    private static Expedition Find(FactionsEnum id) =>
        ExpeditionManager.TryGetInstance(out var expeditions) && expeditions.GetExpedition(id) is { isDisbanded: false } expedition ? expedition : null;

    /// <summary>
    /// Whether two units belong to guilds that are at war with each other and stand where that counts
    /// </summary>
    public static bool AreEnemies(BaseUnit unit, BaseUnit other)
    {
        // Almost always there is no war at all, and this is asked for every look of every monster
        if (Volatile.Read(ref s_running) == 0 || unit == null || other == null)
            return false;

        return unit.GetOwnerCharacter() is { Expedition: { War: { IsFinished: false } war } expedition } first &&
               other.GetOwnerCharacter() is { Expedition: { } otherExpedition } second &&
               ReferenceEquals(war, otherExpedition.War) && !ReferenceEquals(expedition, otherExpedition) &&
               MayFightHere(first) && MayFightHere(second);
    }

    private static bool MayFightHere(Character character) =>
        character.Transform.InstanceId == WorldManager.DefaultInstanceId && !character.Buffs.CheckBuffTag((uint)BuffConstants.TagPrisoner) &&
        !s_peacefulZoneGroups.Contains(ZoneManager.Instance.GetZoneByKey(character.Transform.ZoneId)?.GroupId ?? 0);

    public void Load()
    {
        lock (_lock)
        {
            _wars.Clear();
            using var connection = MySQL.CreateConnection();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT * FROM expedition_wars ORDER BY id";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                _wars.Add(new ExpeditionWar
                {
                    Id = reader.GetUInt32("id"),
                    DeclarerId = (FactionsEnum)reader.GetUInt32("declarer_id"),
                    DeclarerName = reader.GetString("declarer_name"),
                    DefenderId = (FactionsEnum)reader.GetUInt32("defender_id"),
                    DefenderName = reader.GetString("defender_name"),
                    DeclaredAt = reader.GetDateTime("declared_at"),
                    EndsAt = reader.GetDateTime("ends_at"),
                    DeclarerKills = reader.GetInt32("declarer_kills"),
                    DefenderKills = reader.GetInt32("defender_kills"),
                    IsFinished = reader.GetBoolean("finished")
                });
            }
        }
    }

    /// <summary>
    /// Puts the wars that were running when the server stopped back on their guilds
    /// </summary>
    internal void Resume(IReadOnlyDictionary<FactionsEnum, Expedition> expeditions)
    {
        lock (_lock)
        {
            foreach (var war in _wars.Where(war => !war.IsFinished))
            {
                if (Enabled && expeditions.TryGetValue(war.DeclarerId, out var declarer) && expeditions.TryGetValue(war.DefenderId, out var defender))
                {
                    declarer.War = defender.War = war;
                    continue;
                }

                war.IsFinished = true;
                Store(war);
            }

            CountRunning();
        }
    }

    private void CountRunning() => Volatile.Write(ref s_running, _wars.Count(war => !war.IsFinished));

    /// <summary>Wars that a guild has won, lost and ended without a winner</summary>
    public (int Won, int Lost, int Drawn) GetRecord(FactionsEnum expeditionId)
    {
        lock (_lock)
        {
            var outcomes = _wars.Where(war => war.IsFinished && war.Includes(expeditionId)).Select(war => war.GetOutcomeFor(expeditionId)).ToList();
            return (outcomes.Count(outcome => outcome > 0), outcomes.Count(outcome => outcome < 0), outcomes.Count(outcome => outcome == 0));
        }
    }

    private int CountWarsToday(FactionsEnum declarer, FactionsEnum defender, DateTime now)
    {
        lock (_lock)
            return _wars.Count(war => war.DeclarerId == declarer && war.DefenderId == defender && war.DeclaredAt.Date == now.Date);
    }

    /// <summary>
    /// The fee goes up with every war against the same guild on one day
    /// </summary>
    internal long GetFee(FactionsEnum declarer, FactionsEnum defender, DateTime now) =>
        GroupLevelGameData.Instance.GetSetting(FeeSetting, 1000000) * (CountWarsToday(declarer, defender, now) + 1);

    /// <returns>Why there can be no war between the two guilds now, null when there can be one</returns>
    internal static string GetObstacle(Expedition own, Expedition target, DateTime now)
    {
        if (target == null || target.isDisbanded || ReferenceEquals(own, target))
            return "This player is in no other guild.";
        if (own.Progress.Level < MinLevel || target.Progress.Level < MinLevel)
            return $"Only guilds of level {MinLevel} or higher can go to war.";
        if (own.War != null)
            return "Your guild is already at war.";
        if (target.War != null)
            return $"{target.Name} is already at war.";
        if (own.ProtectTime > now)
            return "Your guild is under protection. End it before you declare a war.";
        return target.ProtectTime > now ? $"{target.Name} is under protection." : null;
    }

    private static Expedition FindTarget(Character character, uint targetObjId, DateTime now)
    {
        if (!Enabled || character?.Expedition is not { isDisbanded: false } own)
            return null;

        if (own.OwnerId != character.Id)
        {
            character.SendErrorMessage(ErrorMessageType.OnlyExpeditionOwner);
            return null;
        }

        var target = WorldManager.Instance.GetCharacterByObjId(targetObjId)?.Expedition;
        if (GetObstacle(own, target, now) is not { } obstacle)
            return target;

        character.SendMessage(obstacle);
        return null;
    }

    public void SendFee(Character character, uint targetObjId)
    {
        var now = DateTime.UtcNow;
        if (FindTarget(character, targetObjId, now) is { } target)
            character.SendPacket(new SCExpeditionWarDeclarationMoneyPacket(targetObjId, (uint)GetFee(character.Expedition.Id, target.Id, now)));
    }

    public void Declare(Character character, uint targetObjId, uint offeredFee)
    {
        var now = DateTime.UtcNow;
        if (FindTarget(character, targetObjId, now) is not { } target)
            return;

        lock (_lock)
        {
            var own = character.Expedition;
            var fee = GetFee(own.Id, target.Id, now);
            if (GetObstacle(own, target, now) != null)
                return;
            if (offeredFee < fee)
            {
                character.SendMessage("The fee for this war has changed. Please try again.");
                return;
            }

            if (character.Money < fee || !character.SubtractMoney(SlotType.Inventory, (int)fee, ItemTaskType.DeclareExpeditionWar))
            {
                character.SendErrorMessage(ErrorMessageType.NotEnoughMoney);
                return;
            }

            Begin(own, target, now);
        }
    }

    internal ExpeditionWar Begin(Expedition declarer, Expedition defender, DateTime now)
    {
        lock (_lock)
        {
            var war = new ExpeditionWar
            {
                DeclarerId = declarer.Id,
                DeclarerName = declarer.Name,
                DefenderId = defender.Id,
                DefenderName = defender.Name,
                DeclaredAt = now,
                EndsAt = now.AddMilliseconds(GroupLevelGameData.Instance.GetSetting(DurationSetting, 3600000))
            };
            Store(war);
            _wars.Add(war);
            declarer.War = defender.War = war;
            CountRunning();

            Broadcast(new SCExpeditionWarStatePacket((uint)declarer.Id, (uint)defender.Id, true, DateTime.UnixEpoch, false));
            SendScore(war);
            Tell(war, $"{declarer.Name} has declared war on {defender.Name}. It ends in {(war.EndsAt - now).TotalMinutes:0} minutes.");
            Logger.Info($"[GUILDWAR] {declarer.Name} declared war on {defender.Name}");
            return war;
        }
    }

    /// <summary>
    /// Counts a player who was killed by an enemy of a running war
    /// </summary>
    public void OnKill(Character killer, Character victim)
    {
        var expedition = killer.Expedition;
        if (expedition?.War is not { IsFinished: false } war)
            return;

        lock (_lock)
        {
            if (war.IsFinished)
                return;
            war.AddKill(expedition.Id, killer.Id, killer.Name, [(byte)killer.Ability1, (byte)killer.Ability2, (byte)killer.Ability3], victim.Id);
            Store(war);
        }

        SendScore(war);
        Logger.Info($"[GUILDWAR] {killer.Name} killed {victim.Name}, {war.DeclarerName} {war.DeclarerKills} to {war.DefenderKills} {war.DefenderName}");
    }

    /// <summary>
    /// Ends the wars whose time is over
    /// </summary>
    public void EndFinished(DateTime now)
    {
        if (Volatile.Read(ref s_running) == 0)
            return;

        List<ExpeditionWar> over;
        lock (_lock)
            over = _wars.Where(war => !war.IsFinished && war.EndsAt <= now).ToList();
        foreach (var war in over)
            End(war, now);
    }

    public void End(ExpeditionWar war, DateTime now)
    {
        Expedition declarer, defender;
        lock (_lock)
        {
            if (war.IsFinished)
                return;
            war.IsFinished = true;
            if (war.EndsAt > now)
                war.EndsAt = now;
            Store(war);
            CountRunning();

            declarer = Find(war.DeclarerId);
            defender = Find(war.DefenderId);
            foreach (var expedition in new[] { declarer, defender })
                if (expedition != null)
                    expedition.War = null;

            if (declarer != null && defender != null && CountWarsToday(war.DeclarerId, war.DefenderId, now) >= WarsUntilProtection)
                Protect(defender, now);
        }

        // The end of the war has to come before the last score, or the client shows a draw to both guilds
        Broadcast(new SCExpeditionWarStatePacket((uint)war.DeclarerId, (uint)war.DefenderId, false, defender?.ProtectTime ?? DateTime.UnixEpoch, true));
        Broadcast(new SCExpeditionWarResultPacket((uint)war.DeclarerId, (uint)war.DefenderId, war.Result));
        foreach (var expedition in new[] { declarer, defender })
        {
            if (expedition == null)
                continue;
            expedition.SendPacket(new SCExpeditionWarKillScorePacket(new ExpeditionWarScore(war, expedition.Id, now)));
            expedition.SendDescription();
            var outcome = war.GetOutcomeFor(expedition.Id);
            SendRewards(war, expedition, outcome);
            foreach (var member in OnlineMembers(expedition))
                member.SendMessage($"The war is over. {war.DeclarerName} {war.DeclarerKills} to {war.DefenderKills} {war.DefenderName}, {(outcome > 0 ? "your guild has won" : outcome < 0 ? "your guild has lost" : $"nobody has won. It takes at least {ExpeditionWar.KillsToWin} kills")}.");
        }

        Logger.Info($"[GUILDWAR] War over, {war.DeclarerName} {war.DeclarerKills} to {war.DefenderKills} {war.DefenderName}");
    }

    /// <summary>
    /// Members who killed or were killed get the reward of the war by mail
    /// </summary>
    private static void SendRewards(ExpeditionWar war, Expedition expedition, int outcome)
    {
        if (outcome == 0)
            return;

        var data = GroupLevelGameData.Instance;
        var itemId = (uint)data.GetSetting(outcome > 0 ? WinnerItemSetting : LoserItemSetting, 0);
        var count = (int)data.GetSetting(outcome > 0 ? WinnerCountSetting : LoserCountSetting, 0);
        if (itemId == 0 || count <= 0)
            return;

        foreach (var member in OnlineMembers(expedition).Where(member => war.HasFought(member.Id) && !BotManager.IsBot(member)))
        {
            var mail = new BaseMail
            {
                MailType = MailType.Normal,
                Title = outcome > 0 ? "Guild war won" : "Guild war lost",
                ReceiverName = member.Name
            };
            mail.Header.SenderName = expedition.Name;
            mail.Header.ReceiverId = member.Id;
            mail.Body.Text = $"{war.DeclarerName} {war.DeclarerKills} to {war.DefenderKills} {war.DefenderName}";
            mail.Body.SendDate = DateTime.UtcNow;
            mail.Body.RecvDate = DateTime.UtcNow;
            if (!mail.SendWithItem(member.Inventory.MailAttachments, itemId, count))
                Logger.Error($"The guild war reward {itemId} could not be sent to {member.Name} ({member.Id})");
        }
    }

    public void SendScore(Character character)
    {
        if (character?.Expedition is { War: { } war } expedition)
            character.SendPacket(new SCExpeditionWarKillScorePacket(new ExpeditionWarScore(war, expedition.Id, DateTime.UtcNow)));
    }

    private static void SendScore(ExpeditionWar war)
    {
        var now = DateTime.UtcNow;
        foreach (var id in new[] { war.DeclarerId, war.DefenderId })
            Find(id)?.SendPacket(new SCExpeditionWarKillScorePacket(new ExpeditionWarScore(war, id, now)));
    }

    public void SendHistory(Character character)
    {
        if (!Enabled || character?.Expedition is not { } expedition)
            return;

        List<ExpeditionWar> wars;
        lock (_lock)
            wars = _wars.Where(war => war.IsFinished && war.Includes(expedition.Id)).OrderByDescending(war => war.DeclaredAt).Take(50).ToList();
        character.SendPacket(new SCExpeditionWarHistoriesPacket(wars));
    }

    /// <summary>
    /// Tells a character who enters the world about the running wars
    /// </summary>
    public void OnEnterWorld(Character character)
    {
        if (!Enabled || Volatile.Read(ref s_running) == 0 || BotManager.IsBot(character))
            return;

        List<ExpeditionWar> wars;
        lock (_lock)
            wars = _wars.Where(war => !war.IsFinished).ToList();
        foreach (var war in wars)
            character.SendPacket(new SCExpeditionWarStatePacket((uint)war.DeclarerId, (uint)war.DefenderId, true, DateTime.UnixEpoch, false));
        SendScore(character);
    }

    /// <summary>
    /// Keeps a guild safe from wars, by a Peace Treaty or after several wars on one day
    /// </summary>
    public void Protect(Expedition expedition, DateTime now)
    {
        var start = expedition.ProtectTime > now ? expedition.ProtectTime : now;
        SetProtection(expedition, start.AddSeconds(GroupLevelGameData.Instance.GetSetting(ProtectionSetting, 172800)));
    }

    public void CancelProtection(Character character)
    {
        if (!Enabled || character?.Expedition is not { } expedition || expedition.ProtectTime <= DateTime.UtcNow)
            return;

        if (expedition.OwnerId != character.Id)
        {
            character.SendErrorMessage(ErrorMessageType.OnlyExpeditionOwner);
            return;
        }

        SetProtection(expedition, DateTime.UnixEpoch);
    }

    private void SetProtection(Expedition expedition, DateTime until)
    {
        expedition.ProtectTime = until;
        StoreExpedition(expedition);
        expedition.SendPacket(new SCSetExpeditionProtectDatePacket(until));
        expedition.SendDescription();
        Logger.Info($"[GUILDWAR] {expedition.Name} is under protection until {until:u}");
    }

    /// <summary>
    /// Has to be called when a guild is gone, because its number can be given to a new guild
    /// </summary>
    public void ForgetExpedition(Expedition expedition)
    {
        if (expedition.War is { } running)
            End(running, DateTime.UtcNow);

        lock (_lock)
        {
            foreach (var war in _wars.Where(war => war.Includes(expedition.Id)))
            {
                if (war.DeclarerId == expedition.Id)
                    war.DeclarerId = FactionsEnum.Invalid;
                else
                    war.DefenderId = FactionsEnum.Invalid;
                Store(war);
            }
        }
    }

    private static IEnumerable<Character> OnlineMembers(Expedition expedition) =>
        expedition.GetMembers().Select(member => WorldManager.Instance.GetCharacterById(member.CharacterId)).Where(character => character != null);

    private static void Tell(ExpeditionWar war, string message)
    {
        foreach (var expedition in new[] { Find(war.DeclarerId), Find(war.DefenderId) })
        {
            if (expedition == null)
                continue;
            foreach (var member in OnlineMembers(expedition))
                member.SendMessage(message);
        }
    }

    private static void Broadcast(GamePacket packet)
    {
        if (WorldManager.TryGetInstance(out var world))
            world.BroadcastPacketToServer(packet);
    }

    private static void StoreInDatabase(ExpeditionWar war)
    {
        try
        {
            using var connection = MySQL.CreateConnection();
            using var command = connection.CreateCommand();
            command.CommandText = war.Id == 0
                ? """
                  INSERT INTO expedition_wars(`declarer_id`, `declarer_name`, `defender_id`, `defender_name`, `declared_at`, `ends_at`, `declarer_kills`, `defender_kills`, `finished`)
                  VALUES (@declarer_id, @declarer_name, @defender_id, @defender_name, @declared_at, @ends_at, @declarer_kills, @defender_kills, @finished)
                  """
                : """
                  UPDATE expedition_wars SET `declarer_id` = @declarer_id, `defender_id` = @defender_id, `ends_at` = @ends_at,
                  `declarer_kills` = @declarer_kills, `defender_kills` = @defender_kills, `finished` = @finished WHERE `id` = @id
                  """;
            command.Parameters.AddWithValue("@id", war.Id);
            command.Parameters.AddWithValue("@declarer_id", (uint)war.DeclarerId);
            command.Parameters.AddWithValue("@declarer_name", war.DeclarerName);
            command.Parameters.AddWithValue("@defender_id", (uint)war.DefenderId);
            command.Parameters.AddWithValue("@defender_name", war.DefenderName);
            command.Parameters.AddWithValue("@declared_at", war.DeclaredAt);
            command.Parameters.AddWithValue("@ends_at", war.EndsAt);
            command.Parameters.AddWithValue("@declarer_kills", war.DeclarerKills);
            command.Parameters.AddWithValue("@defender_kills", war.DefenderKills);
            command.Parameters.AddWithValue("@finished", war.IsFinished);
            command.ExecuteNonQuery();
            if (war.Id == 0)
                war.Id = (uint)command.LastInsertedId;
        }
        catch (Exception e)
        {
            Logger.Error(e, $"The war between {war.DeclarerName} and {war.DefenderName} could not be saved");
        }
    }
}
