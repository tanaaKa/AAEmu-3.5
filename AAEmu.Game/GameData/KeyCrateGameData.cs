using AAEmu.Commons.Utils;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.GameData.Framework;
using AAEmu.Game.Models.Game.Items.Loots;
using AAEmu.Game.Utils.DB;

using Microsoft.Data.Sqlite;

namespace AAEmu.Game.GameData;

/// <summary>
/// Crates that are opened with a key
/// </summary>
[GameData]
public class KeyCrateGameData : Singleton<KeyCrateGameData>, IGameDataLoader
{
    private sealed record KeyCrate(uint LootPackId, HashSet<uint> CrateIds, HashSet<uint> KeyIds);

    private List<KeyCrate> _crates = [];

    public bool IsCrate(uint itemId) => _crates.Exists(crate => crate.CrateIds.Contains(itemId));

    /// <summary>The keys that open a crate</summary>
    public IReadOnlyCollection<uint> GetKeys(uint crateId) => _crates.Find(crate => crate.CrateIds.Contains(crateId))?.KeyIds ?? [];

    /// <summary>
    /// The contents of a crate. Items that this version of the game does not have are left out, they could only make a crate impossible to open.
    /// </summary>
    public LootPack GetContents(uint crateId)
    {
        var crate = _crates.Find(row => row.CrateIds.Contains(crateId));
        var pack = crate == null ? null : LootGameData.Instance.GetPack(crate.LootPackId);
        if (pack == null)
            return null;

        var known = pack.Loots.Where(loot => ItemManager.Instance.GetTemplate(loot.ItemId) != null).ToList();
        return new LootPack
        {
            Id = pack.Id,
            GroupCount = pack.GroupCount,
            Loots = known,
            Groups = pack.Groups,
            ActabilityGroups = pack.ActabilityGroups,
            LootsByGroupNo = known.GroupBy(loot => loot.Group).ToDictionary(group => group.Key, group => group.ToList())
        };
    }

    public void Load(SqliteConnection connection, SqliteConnection connection2)
    {
        var crates = new Dictionary<uint, KeyCrate>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT * FROM gacha_loot_packs ORDER BY id";
            using var reader = new SQLiteWrapperReader(command.ExecuteReader());
            while (reader.Read())
            {
                if (reader.GetBoolean("active", true))
                    crates.Add(reader.GetUInt32("id"), new KeyCrate(reader.GetUInt32("loot_pack_id"), [], []));
            }
        }

        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT * FROM gacha_loot_pack_items";
            using var reader = new SQLiteWrapperReader(command.ExecuteReader());
            while (reader.Read())
            {
                if (!crates.TryGetValue(reader.GetUInt32("gacha_loot_pack_id"), out var crate))
                    continue;

                (reader.GetInt32("kind", 0) == 0 ? crate.CrateIds : crate.KeyIds).Add(reader.GetUInt32("item_id"));
            }
        }

        _crates = [.. crates.Values];
    }

    public void PostLoad()
    {
    }
}
