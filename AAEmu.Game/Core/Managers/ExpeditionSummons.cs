using System.Collections.Concurrent;
using System.Numerics;

using AAEmu.Commons.Utils;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.GameData;
using AAEmu.Game.Models;
using AAEmu.Game.Models.Game;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Expeditions;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Actions;
using AAEmu.Game.Models.Game.Items.Templates;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Teleport;
using AAEmu.Game.Models.Game.World;
using AAEmu.Game.Models.Tasks.Expeditions;

using NLog;

namespace AAEmu.Game.Core.Managers;

/// <summary>
/// Calling guild members with a Guild Flare. Each of them is asked and goes to the caller after saying yes.
/// </summary>
public class ExpeditionSummons : Singleton<ExpeditionSummons>
{
    /// <summary>Skill that the client of a called member casts</summary>
    public const uint SkillId = 31602;

    /// <summary>More names than this are not from the client</summary>
    public const int MaxNames = 100;

    // Number of the setting in content_configs
    private const uint ItemSetting = 112;

    // The window of the client closes after a minute
    private static readonly TimeSpan s_lifetime = TimeSpan.FromSeconds(70);

    // The skill takes 3 seconds
    private static readonly TimeSpan s_castWait = TimeSpan.FromSeconds(6);

    private static Logger Logger { get; } = LogManager.GetCurrentClassLogger();

    private sealed record Call(Character Caller, Expedition Expedition, WorldInstance World, uint ZoneId, Vector3 Position, float Yaw, DateTime ExpiresAt)
    {
        public bool IsAccepted { get; set; }
        public bool IsCast { get; set; }
    }

    private readonly ConcurrentDictionary<uint, Call> _calls = [];

    public static bool Enabled => AppConfiguration.Instance.ExtraFeatures.GuildSummon;

    /// <summary>
    /// Why a character cannot use or answer a flare now, null when nothing is in the way
    /// </summary>
    internal static string GetObstacle(Character character)
    {
        if (character.IsDead)
            return "dead";
        if (character.Transform.InstanceId != WorldManager.DefaultInstanceId)
            return "in a dungeon or arena";
        if (character.Buffs.CheckBuffTag((uint)BuffConstants.TagPrisoner) || TrialManager.Instance.IsPlayerInCourt(character.Id))
            return "in prison or on trial";
        if (character.Buffs.CheckBuff((uint)BuffConstants.Retribution))
            return "marked by Retribution";
        if (character.Inventory?.GetEquippedBySlot(EquipmentItemSlot.Backpack)?.Template is BackpackTemplate { BackpackType: BackpackType.TradePack } ||
            character.Buffs.CheckBuffTag((uint)BuffConstants.TagOverburdened))
            return "carrying a trade pack";
        return character.IsInBattle ? "in combat" : null;
    }

    public void Request(Character caller, IReadOnlyList<string> names)
    {
        if (!Enabled || caller?.Expedition is not { isDisbanded: false } expedition || expedition.GetMember(caller) == null)
            return;

        if (GetObstacle(caller) is { } callersObstacle)
        {
            caller.SendMessage($"You cannot call anybody while you are {callersObstacle}.");
            return;
        }

        var data = GroupLevelGameData.Instance;
        var itemId = (uint)data.GetSetting(ItemSetting, 39037);
        var limit = data.GetExpeditionLevel(expedition.Progress.Level)?.SummonLimit ?? 10;
        var called = new List<Character>();
        foreach (var name in names.Where(name => !string.IsNullOrWhiteSpace(name)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (called.Count >= limit)
                break;
            if (WorldManager.Instance.GetCharacter(name) is not { } member || member.Id == caller.Id || !ReferenceEquals(member.Expedition, expedition))
                continue;
            if (GetObstacle(member) is { } obstacle)
                caller.SendMessage($"{member.Name} cannot come, {obstacle}.");
            else
                called.Add(member);
        }

        if (called.Count == 0)
            return;

        if (caller.Inventory.ConsumeItem([SlotType.Inventory], ItemTaskType.ExpeditionSummon, itemId, 1, null) < 1)
        {
            caller.SendErrorMessage(ErrorMessageType.NotEnoughItem);
            return;
        }

        var place = caller.Transform.World;
        var call = new Call(caller, expedition, caller.ParentWorld, caller.Transform.ZoneId, place.Position, place.Rotation.Z, DateTime.UtcNow + s_lifetime);
        foreach (var member in called)
        {
            _calls[member.Id] = call with { };
            // A bot has no window to answer in and comes by itself
            if (BotManager.IsBot(member))
                Reply(member, true, caller.Name);
            else
                member.SendPacket(new SCExpeditionSummonSuggestPacket(caller.Name, call.ZoneId, place.Position.X, place.Position.Y, place.Position.Z));
        }

        caller.SendPacket(new SCExpeditionSummonGetPacket(called.Select(member => member.Id).ToList()));
        Logger.Info($"[GUILD] {caller.Name} calls {called.Count} members of {expedition.Name}");
    }

    public void Reply(Character member, bool isAccepted, string callerName)
    {
        if (member == null || !_calls.TryGetValue(member.Id, out var call) || !string.Equals(call.Caller.Name, callerName, StringComparison.OrdinalIgnoreCase))
            return;

        if (!isAccepted)
        {
            // The window also says no when it closes after a yes
            if (!call.IsAccepted && _calls.TryRemove(member.Id, out _))
                call.Caller.SendMessage($"{member.Name} does not come.");
            return;
        }

        if (call.IsAccepted)
            return;
        call.IsAccepted = true;
        member.SendPacket(new SCExpeditionSummonPacket());
        TaskManager.Instance.Schedule(new ExpeditionSummonTask(member), s_castWait);
    }

    /// <summary>
    /// The client of a called member has started the skill
    /// </summary>
    public void NoteCast(Character member)
    {
        if (_calls.TryGetValue(member.Id, out var call) && call.IsAccepted)
            call.IsCast = true;
    }

    internal void CompleteWithoutCast(Character member)
    {
        if (!_calls.TryGetValue(member.Id, out var call) || !call.IsAccepted || call.IsCast)
            return;
        if (!BotManager.IsBot(member))
            Logger.Info($"[GUILD] The client of {member.Name} did not cast skill {SkillId} after the call, the server moves the character itself");
        Complete(member);
    }

    /// <summary>
    /// Takes a member who said yes to the place of the call
    /// </summary>
    public bool Complete(Character member)
    {
        if (!_calls.TryGetValue(member.Id, out var call) || !call.IsAccepted || !_calls.TryRemove(member.Id, out _))
            return false;

        if (DateTime.UtcNow > call.ExpiresAt || !ReferenceEquals(member.Expedition, call.Expedition) || !ReferenceEquals(call.Caller.Expedition, call.Expedition))
            return false;

        if (GetObstacle(member) is { } obstacle)
        {
            member.SendMessage($"You cannot follow the call while you are {obstacle}.");
            return false;
        }

        if (!SkillTeleportLanding.CanLand(member, call.World, call.ZoneId, call.Position, call.Yaw))
        {
            Logger.Warn($"{member.Name} ({member.Id}) cannot be taken to zone {call.ZoneId}, {call.Position}");
            return false;
        }

        // Not all on the same spot
        var angle = Random.Shared.NextSingle() * MathF.Tau;
        var position = call.Position + new Vector3(MathF.Cos(angle), MathF.Sin(angle), 0.3f);
        SkillTeleportLanding.Apply(member, call.World, call.ZoneId, position, call.Yaw, TeleportReason.ExpeditionSummon);
        return true;
    }

    public void OnLogout(Character character) => _calls.TryRemove(character.Id, out _);
}
