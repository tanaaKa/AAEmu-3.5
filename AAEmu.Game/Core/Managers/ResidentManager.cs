using AAEmu.Commons.Utils;
using AAEmu.Commons.Utils.DB;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.GameData;
using AAEmu.Game.Models;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.DoodadObj;
using AAEmu.Game.Models.Game.Housing;
using AAEmu.Game.Models.Game.Mails;

using MySql.Data.MySqlClient;

using NLog;

namespace AAEmu.Game.Core.Managers;

/// <summary>
/// The residents of the zones with a community center. Owning a finished house makes a resident, donations give
/// contribution points, and a developed center shares the fees of its zone by those points.
/// </summary>
public class ResidentManager : Singleton<ResidentManager>
{
    public const int MembersPerReply = 50;

    private sealed class ZoneState
    {
        public long Money { get; set; }
        public Dictionary<uint, int> Points { get; } = [];
    }

    private static Logger Logger { get; } = LogManager.GetCurrentClassLogger();

    private readonly Lock _lock = new();
    private readonly Dictionary<uint, ZoneState> _zones = [];
    private readonly Dictionary<uint, (byte Level, uint Family)> _people = [];
    private readonly Dictionary<uint, uint> _donations = [];
    private readonly HashSet<uint> _changedZones = [];
    private readonly HashSet<(uint ZoneGroupId, uint CharacterId)> _changedMembers = [];

    /// <summary>The owner and zone group of every home, replaced by tests</summary>
    internal Func<IEnumerable<(uint OwnerId, uint ZoneGroupId)>> Homes { get; set; } = FindHomes;

    /// <summary>Whether a zone group has a community center, replaced by tests</summary>
    internal Func<uint, bool> HasCenter { get; set; } = zoneGroupId => ResidentGameData.Instance.Workbenches.ContainsKey(zoneGroupId);

    /// <summary>Sends the share of a resident, replaced by tests</summary>
    internal Func<uint, Settlement, bool> SendDividend { get; set; } = SendDividendMail;

    /// <summary>
    /// The numbers in the letter about a share
    /// </summary>
    internal readonly record struct Settlement(uint ZoneGroupId, long TotalPoints, int Points, long Money, long Dividend);

    public static bool Enabled => AppConfiguration.Instance.ExtraFeatures.CommunityCenters;

    private static IEnumerable<(uint OwnerId, uint ZoneGroupId)> FindHomes()
    {
        return HousingManager.Instance.GetHouses()
            .Where(house => house.OwnerId > 0 && house.CurrentStep == -1 && ResidentGameData.Instance.QualifiesForResidency(house.Template.CategoryId))
            .Select(house => (house.OwnerId, ZoneGroupOf(house)));
    }

    private static uint ZoneGroupOf(House house) => ZoneManager.Instance.GetZoneByKey(house.Transform.ZoneId)?.GroupId ?? 0;

    private static uint ZoneGroupOf(Character character) => ZoneManager.Instance.GetZoneByKey(character.Transform.ZoneId)?.GroupId ?? 0;

    private static Character FindOnline(uint characterId) => WorldManager.TryGetInstance(out var worldManager) ? worldManager.GetCharacterById(characterId) : null;

    #region Residency

    /// <summary>
    /// Compares the residencies of a character with the houses it owns now
    /// </summary>
    public void Refresh(uint characterId)
    {
        if (!Enabled || characterId == 0)
            return;

        var gained = new List<uint>();
        var lost = new List<uint>();
        lock (_lock)
        {
            var homes = Homes().Where(home => home.OwnerId == characterId && HasCenter(home.ZoneGroupId)).Select(home => home.ZoneGroupId).ToHashSet();
            foreach (var (zoneGroupId, zone) in _zones)
            {
                if (homes.Contains(zoneGroupId) || !zone.Points.Remove(characterId))
                    continue;

                // The contribution is gone together with the residency
                _changedMembers.Add((zoneGroupId, characterId));
                lost.Add(zoneGroupId);
            }

            gained.AddRange(homes.Where(zoneGroupId => ZoneOf(zoneGroupId).Points.TryAdd(characterId, 0)));
        }

        if (gained.Count + lost.Count == 0)
            return;

        var character = FindOnline(characterId);
        foreach (var zoneGroupId in lost)
            character?.SendPacket(new SCResidentMapPacket((ushort)zoneGroupId, false));
        foreach (var zoneGroupId in gained)
        {
            character?.SendPacket(new SCResidentMapPacket((ushort)zoneGroupId, true));
            character?.SendPacket(new SCResidentInfoPacket((ushort)zoneGroupId, characterId, 0));
        }

        Logger.Debug($"[RESIDENT] character {characterId} became a resident of [{string.Join(", ", gained)}] and left [{string.Join(", ", lost)}]");
    }

    /// <summary>
    /// Tells a character where it is a resident
    /// </summary>
    public void OnEnterWorld(Character character)
    {
        if (!Enabled)
            return;

        Refresh(character.Id);
        List<(uint ZoneGroupId, int Points)> residencies;
        lock (_lock)
        {
            _people[character.Id] = (character.Level, character.Family);
            residencies = _zones.Where(zone => zone.Value.Points.ContainsKey(character.Id)).Select(zone => (zone.Key, zone.Value.Points[character.Id])).ToList();
        }

        foreach (var (zoneGroupId, points) in residencies)
        {
            character.SendPacket(new SCResidentMapPacket((ushort)zoneGroupId, true));
            character.SendPacket(new SCResidentInfoPacket((ushort)zoneGroupId, character.Id, points));
        }
    }

    public bool IsResident(uint characterId, uint zoneGroupId)
    {
        lock (_lock)
            return _zones.TryGetValue(zoneGroupId, out var zone) && zone.Points.ContainsKey(characterId);
    }

    /// <summary>
    /// The contribution points of a character in a zone, 0 for strangers
    /// </summary>
    public int GetPoints(uint characterId, uint zoneGroupId)
    {
        lock (_lock)
            return _zones.TryGetValue(zoneGroupId, out var zone) ? zone.Points.GetValueOrDefault(characterId) : 0;
    }

    /// <summary>
    /// Checks a requirement on the residency
    /// </summary>
    /// <param name="character"></param>
    /// <param name="requiredZoneGroupId">0 for the zone the character is in</param>
    /// <param name="requiredPoints"></param>
    public bool Meets(Character character, uint requiredZoneGroupId, uint requiredPoints)
    {
        if (!Enabled || character == null)
            return true;

        var zoneGroupId = requiredZoneGroupId > 0 ? requiredZoneGroupId : ZoneGroupOf(character);
        return IsResident(character.Id, zoneGroupId) && GetPoints(character.Id, zoneGroupId) >= requiredPoints;
    }

    private ZoneState ZoneOf(uint zoneGroupId)
    {
        if (!_zones.TryGetValue(zoneGroupId, out var zone))
            _zones[zoneGroupId] = zone = new ZoneState();
        return zone;
    }

    #endregion

    #region Contribution

    /// <summary>
    /// Remembers that a skill really delivered a donation
    /// </summary>
    public void NoteDonation(uint characterId, uint skillId)
    {
        lock (_lock)
            _donations[characterId] = skillId;
    }

    /// <summary>
    /// Whether the skill delivered a donation that did not give its points yet
    /// </summary>
    public bool TakeDonation(uint characterId, uint skillId)
    {
        lock (_lock)
            return _donations.Remove(characterId, out var donated) && donated == skillId;
    }

    /// <summary>
    /// Gives contribution points to a resident of the zone the character is in
    /// </summary>
    public void AddPoints(Character character, int points) => AddPoints(character, ZoneGroupOf(character), points);

    internal void AddPoints(Character character, uint zoneGroupId, int points)
    {
        if (!Enabled || points <= 0)
            return;

        int total;
        lock (_lock)
        {
            // Strangers may donate, but only residents get points for it
            if (!_zones.TryGetValue(zoneGroupId, out var zone) || !zone.Points.TryGetValue(character.Id, out var current))
                return;

            total = zone.Points[character.Id] = (int)Math.Min((long)current + points, int.MaxValue);
            _changedMembers.Add((zoneGroupId, character.Id));
        }

        character.SendPacket(new SCResidentInfoPacket((ushort)zoneGroupId, character.Id, total));
        Logger.Debug($"[RESIDENT] {character.Name} has {total} contribution points in zone group {zoneGroupId}");
    }

    /// <summary>
    /// Puts a part of the money a player spent into the pool of the zone
    /// </summary>
    /// <param name="character"></param>
    /// <param name="spent">Only money that cannot be had back, otherwise buying and selling would create money</param>
    public void AddFee(Character character, long spent)
    {
        if (Enabled && spent > 0 && !BotManager.IsBot(character))
            AddFee(ZoneGroupOf(character), spent, AppConfiguration.Instance.ExtraFeatures.CommunityCenterFeePercent);
    }

    internal void AddFee(uint zoneGroupId, long spent, double percent)
    {
        var fee = (long)(spent * Math.Clamp(percent, 0, 100) / 100);
        if (fee <= 0 || !HasCenter(zoneGroupId))
            return;

        lock (_lock)
        {
            ZoneOf(zoneGroupId).Money += fee;
            _changedZones.Add(zoneGroupId);
        }
    }

    /// <summary>
    /// Shares the pool of a zone by the contribution points and starts over.
    /// Without points or money nothing is lost, both wait for the next time.
    /// </summary>
    public void PayOut(uint zoneGroupId)
    {
        if (!Enabled)
            return;

        var shares = new List<(uint CharacterId, Settlement Settlement)>();
        lock (_lock)
        {
            if (!_zones.TryGetValue(zoneGroupId, out var zone))
                return;

            var total = zone.Points.Values.Sum(points => (long)points);
            if (total <= 0 || zone.Money <= 0)
            {
                Logger.Info($"[RESIDENT] nothing to share in zone group {zoneGroupId}, {total} points and {zone.Money} copper");
                return;
            }

            foreach (var (characterId, points) in zone.Points.Where(member => member.Value > 0).ToList())
            {
                shares.Add((characterId, new Settlement(zoneGroupId, total, points, zone.Money, (long)((decimal)zone.Money * points / total))));
                zone.Points[characterId] = 0;
                _changedMembers.Add((zoneGroupId, characterId));
            }

            zone.Money = 0;
            _changedZones.Add(zoneGroupId);
        }

        foreach (var (characterId, settlement) in shares)
        {
            if (!SendDividend(characterId, settlement))
                Logger.Error($"[RESIDENT] the share of character {characterId} in zone group {zoneGroupId} could not be sent, {settlement.Dividend} copper");
            FindOnline(characterId)?.SendPacket(new SCResidentInfoPacket((ushort)zoneGroupId, characterId, 0));
        }

        Logger.Info($"[RESIDENT] zone group {zoneGroupId} shared {shares.Sum(share => share.Settlement.Dividend)} copper between {shares.Count} residents");
    }

    private static bool SendDividendMail(uint characterId, Settlement settlement)
    {
        var name = NameManager.Instance.GetCharacterName(characterId);
        if (string.IsNullOrEmpty(name))
            return false;

        var mail = new BaseMail
        {
            MailType = MailType.ResidentBalance,
            ReceiverName = name,
            Title = $"title({settlement.ZoneGroupId})",
        };
        mail.Header.ReceiverId = characterId;
        mail.Header.SenderName = ".residentBalance";
        mail.Header.Extra = (long)settlement.ZoneGroupId << 48;
        mail.Body.Text = FormatDividend(settlement);
        mail.Body.CopperCoins = (int)Math.Min(settlement.Dividend, int.MaxValue);
        mail.Body.SendDate = DateTime.UtcNow;
        mail.Body.RecvDate = DateTime.UtcNow;
        return mail.Send();
    }

    internal static string FormatDividend(Settlement settlement) =>
        $"body('{settlement.ZoneGroupId}', '{settlement.TotalPoints}', '{settlement.Points}', '{settlement.Money}', '{settlement.Money / settlement.TotalPoints}', '{settlement.Dividend}')";

    #endregion

    #region Town hall

    /// <summary>
    /// Answers the window of the resident board
    /// </summary>
    public void SendDescription(Character character, uint zoneGroupId)
    {
        if (!Enabled || !HasCenter(zoneGroupId))
            return;

        SCResidentBalanceInfoPacket packet;
        lock (_lock)
        {
            var zone = ZoneOf(zoneGroupId);
            packet = new SCResidentBalanceInfoPacket((ushort)zoneGroupId, character.Id, zone.Points.Count, zone.Points.GetValueOrDefault(character.Id),
                PointsOf(zone), zone.Money);
        }

        character.SendPacket(packet);
    }

    /// <summary>
    /// Sends the community centers of the world with their stage
    /// </summary>
    public void SendZones(Character character)
    {
        if (!Enabled)
            return;

        List<SCResidentInfoListPacket.Row> rows;
        lock (_lock)
        {
            rows = ResidentGameData.Instance.Workbenches.Select(center =>
            {
                var zone = ZoneOf(center.Key);
                return new SCResidentInfoListPacket.Row((ushort)center.Key, PointsOf(zone), zone.Money, DonationObjects.Instance.GetPhase(center.Value));
            }).ToList();
        }

        character.SendPacket(new SCResidentInfoListPacket(rows));
    }

    /// <summary>
    /// Sends a page of the resident list
    /// </summary>
    /// <param name="character"></param>
    /// <param name="zoneGroupId"></param>
    /// <param name="withOffline"></param>
    /// <param name="startIndex">Counted from 1</param>
    public void SendMembers(Character character, uint zoneGroupId, bool withOffline, int startIndex)
    {
        if (!Enabled || !HasCenter(zoneGroupId))
            return;

        List<(uint Id, int Points)> members;
        lock (_lock)
            members = ZoneOf(zoneGroupId).Points.Select(member => (member.Key, member.Value)).ToList();

        var rows = new List<SCResidentMemberInfoPacket.Row>();
        foreach (var (id, points) in members)
        {
            var online = FindOnline(id);
            if (online is not { IsOnline: true } && !withOffline)
                continue;

            var (level, family) = _people.GetValueOrDefault(id, ((byte)1, 0u));
            rows.Add(new SCResidentMemberInfoPacket.Row(points, id, NameManager.Instance.GetCharacterName(id) ?? string.Empty,
                online?.Level ?? level, online?.Family ?? family, online is { IsOnline: true }, online is { InParty: true }));
        }

        var page = rows.OrderByDescending(row => row.Points).ThenBy(row => row.Name, StringComparer.Ordinal).Skip(Math.Max(0, startIndex - 1)).Take(MembersPerReply).ToList();
        character.SendPacket(new SCResidentMemberInfoPacket((ushort)zoneGroupId, rows.Count, page));
    }

    private static int PointsOf(ZoneState zone) => (int)Math.Min(zone.Points.Values.Sum(points => (long)points), int.MaxValue);

    #endregion

    #region Database

    /// <summary>
    /// Finds the residents and loads their points. The houses have to be there already.
    /// </summary>
    public void Load()
    {
        lock (_lock)
        {
            _zones.Clear();
            _people.Clear();
            _changedZones.Clear();
            _changedMembers.Clear();
            if (!Enabled)
                return;

            foreach (var (ownerId, zoneGroupId) in Homes().Where(home => HasCenter(home.ZoneGroupId)))
                ZoneOf(zoneGroupId).Points.TryAdd(ownerId, 0);

            try
            {
                using var connection = MySQL.CreateConnection();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = "SELECT * FROM resident_zones";
                    using var reader = command.ExecuteReader();
                    while (reader.Read())
                        ZoneOf(reader.GetUInt32("zone_group")).Money = reader.GetInt64("fees");
                }

                using (var command = connection.CreateCommand())
                {
                    command.CommandText = "SELECT * FROM resident_members";
                    using var reader = command.ExecuteReader();
                    while (reader.Read())
                    {
                        var zoneGroupId = reader.GetUInt32("zone_group");
                        var characterId = reader.GetUInt32("character_id");
                        if (ZoneOf(zoneGroupId).Points.ContainsKey(characterId))
                            ZoneOf(zoneGroupId).Points[characterId] = reader.GetInt32("points");
                        else
                            _changedMembers.Add((zoneGroupId, characterId));
                    }
                }

                var residents = _zones.Values.SelectMany(zone => zone.Points.Keys).ToHashSet();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = "SELECT id, level, family FROM characters";
                    using var reader = command.ExecuteReader();
                    while (reader.Read())
                    {
                        if (residents.Contains(reader.GetUInt32("id")))
                            _people[reader.GetUInt32("id")] = (reader.GetByte("level"), reader.GetUInt32("family"));
                    }
                }
            }
            catch (Exception e)
            {
                Logger.Error(e, "The contributions of the residents could not be loaded");
            }

            Logger.Info($"[RESIDENT] {_zones.Sum(zone => zone.Value.Points.Count)} residents in {_zones.Count(zone => zone.Value.Points.Count > 0)} zone groups");
        }
    }

    /// <summary>
    /// Writes what changed since the last save
    /// </summary>
    /// <returns>The number of rows written</returns>
    public int Save(MySqlConnection connection, MySqlTransaction transaction)
    {
        lock (_lock)
        {
            var written = 0;
            try
            {
                foreach (var zoneGroupId in _changedZones)
                {
                    using var command = connection.CreateCommand();
                    command.Transaction = transaction;
                    command.CommandText = "REPLACE INTO `resident_zones` (`zone_group`,`fees`) VALUES (@zone_group,@fees)";
                    command.Parameters.AddWithValue("@zone_group", zoneGroupId);
                    command.Parameters.AddWithValue("@fees", ZoneOf(zoneGroupId).Money);
                    command.ExecuteNonQuery();
                    written++;
                }

                foreach (var (zoneGroupId, characterId) in _changedMembers)
                {
                    var points = ZoneOf(zoneGroupId).Points.GetValueOrDefault(characterId);
                    using var command = connection.CreateCommand();
                    command.Transaction = transaction;
                    command.CommandText = points > 0
                        ? "REPLACE INTO `resident_members` (`character_id`,`zone_group`,`points`) VALUES (@character_id,@zone_group,@points)"
                        : "DELETE FROM `resident_members` WHERE `character_id` = @character_id AND `zone_group` = @zone_group";
                    command.Parameters.AddWithValue("@character_id", characterId);
                    command.Parameters.AddWithValue("@zone_group", zoneGroupId);
                    if (points > 0)
                        command.Parameters.AddWithValue("@points", points);
                    command.ExecuteNonQuery();
                    written++;
                }

                _changedZones.Clear();
                _changedMembers.Clear();
            }
            catch (MySqlException e)
            {
                Logger.Error(e, "The contributions of the residents could not be saved");
            }

            return written;
        }
    }

    #endregion
}
