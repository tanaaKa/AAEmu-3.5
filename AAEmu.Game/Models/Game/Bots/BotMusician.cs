using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Packets.C2G;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Actions;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Skills.Static;
using AAEmu.Game.Models.Tasks.Skills;

using NLog;

namespace AAEmu.Game.Models.Game.Bots;

/// <summary>What a bot plays for its party</summary>
public enum BotTune
{
    /// <summary>Whatever the party is shortest of</summary>
    Any,

    /// <summary>A lute restores health</summary>
    Health,

    /// <summary>A flute restores mana</summary>
    Mana
}

/// <summary>
/// The rules by which bots play for their party, apart from the game so that they can be tested
/// </summary>
public static class BotMusicRules
{
    /// <summary>Nobody needs music above this percentage</summary>
    public const int FullPercent = 98;

    /// <summary>
    /// Reads what comes after "play"
    /// </summary>
    /// <param name="tune">What to play</param>
    /// <param name="isEnd">True when the music should stop</param>
    /// <returns>False for conversation that only begins with the word, such as "play with us later"</returns>
    public static bool TryRead(string argument, out BotTune tune, out bool isEnd)
    {
        tune = BotTune.Any;
        isEnd = false;
        foreach (var word in (argument ?? "").ToLowerInvariant().Split([' ', ',', '.', '!', '?'], StringSplitOptions.RemoveEmptyEntries))
        {
            switch (word)
            {
                case "health" or "heal" or "healing" or "hp" or "life" or "lute":
                    tune = BotTune.Health;
                    break;
                case "mana" or "mp" or "flute":
                    tune = BotTune.Mana;
                    break;
                case "stop" or "off" or "end":
                    isEnd = true;
                    break;
                case "music" or "song" or "tune" or "instrument" or "instruments" or "something" or "some" or "a" or "the" or "your" or "for" or "us" or "me" or "please" or "now":
                    break;
                default:
                    return false;
            }
        }

        return true;
    }

    /// <summary>
    /// What to play next
    /// </summary>
    /// <param name="wanted">What the player asked for</param>
    /// <param name="missingHealth">How much health the party misses, all percentages added up</param>
    /// <param name="missingMana">The same for mana</param>
    /// <param name="number">The place of the bot among those who were asked, every second one plays what is second in need</param>
    public static BotTune Choose(BotTune wanted, int missingHealth, int missingMana, int number)
    {
        if (wanted != BotTune.Any)
            return wanted;

        var (first, second) = missingMana > missingHealth ? (BotTune.Mana, BotTune.Health) : (BotTune.Health, BotTune.Mana);
        return number % 2 == 1 && (missingHealth > 0) == (missingMana > 0) ? second : first;
    }

    /// <summary>What one member misses, small scratches do not count</summary>
    public static int Missing(int percent) => percent >= FullPercent ? 0 : 100 - Math.Max(0, percent);

    /// <summary>
    /// Whether a bot has played enough
    /// </summary>
    /// <param name="songs">How many times it played, once is always done for the one who asks</param>
    /// <param name="missing">What the party still misses of what it plays for</param>
    public static bool IsEnough(int songs, int missing, DateTime now, DateTime until) => songs > 0 && missing <= 0 || now >= until;

    public static ItemCategory InstrumentOf(BotTune tune) => tune == BotTune.Mana ? ItemCategory.Flute : ItemCategory.Lute;
}

/// <summary>
/// Has a bot play its instrument when a player in the party asks for it. A lute gives everybody of the party near it
/// health and a flute mana. A bot without the right instrument buys a plain one, the music depends on the player and not on the instrument.
/// </summary>
public class BotMusician(Bot bot)
{
    private static Logger Logger { get; } = LogManager.GetCurrentClassLogger();

    private const uint PlainLute = 6177;
    private const uint PlainFlute = 6202;

    /// <summary>Music reaches this far, in meters</summary>
    private const float Reach = 15f;

    /// <summary>A bot first walks up to the player it plays for when that one is further away</summary>
    private const float StartDistance = 10f;

    /// <summary>The player went on without the music</summary>
    private const float LeftBehindDistance = 25f;

    private static readonly TimeSpan s_interval = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan s_longestWait = TimeSpan.FromSeconds(30);

    private static int s_orders;
    private static int s_songs;
    private static int s_bought;
    private static int s_refused;

    private Character _listener;
    private BotTune _wanted;
    private BotTune _tune;
    private int _number;
    private int _songs;
    private int _refusals;
    private DateTime _until;
    private DateTime _waitUntil;
    private DateTime _nextCheck;
    private ulong _ownInstrument;

    private static BotsConfig Config => AppConfiguration.Instance.Bots;

    /// <summary>For /bot info</summary>
    public static string Diagnostics => $"played for the party {s_songs} times after {s_orders} orders, {s_bought} instruments bought, {s_refused} refused";

    public bool IsBusy => _listener != null;

    /// <summary>
    /// A player asks for music
    /// </summary>
    /// <param name="listener">Who asks</param>
    /// <param name="number">The place of the bot among those who were asked</param>
    /// <returns>What the bot answers</returns>
    public string Begin(Character character, Character listener, BotTune tune, int number)
    {
        if (!Config.PartyMusic)
            return "I do not play right now";

        var now = DateTime.UtcNow;
        _wanted = tune;
        _number = number;
        _songs = 0;
        _refusals = 0;
        _waitUntil = now + s_longestWait;
        _until = now + TimeSpan.FromSeconds(Math.Max(10, Config.PartyMusicSeconds));
        _nextCheck = default;
        _listener = listener;
        Interlocked.Increment(ref s_orders);

        var (health, mana) = Missing(character);
        _tune = BotMusicRules.Choose(tune, health, mana, number);
        var what = _tune == BotTune.Mana ? "my flute for your mana" : "my lute for your health";
        return character.IsInBattle ? $"I will play {what} after the fight" : $"Playing {what}, stay close";
    }

    /// <summary>
    /// Goes on with the music
    /// </summary>
    /// <returns>True while the bot does nothing else</returns>
    public bool Update(Character character, DateTime now)
    {
        var listener = _listener;
        if (listener == null)
            return false;
        if (now < _nextCheck)
            return _songs > 0 || character.SkillTask != null;
        _nextCheck = now + s_interval;

        var distance = listener.IsOnline && listener.Transform.InstanceId == character.Transform.InstanceId ? character.GetDistanceTo(listener) : float.MaxValue;
        if (character.IsDead || distance == float.MaxValue || _songs > 0 && distance > LeftBehindDistance)
        {
            End(character);
            return false;
        }

        // A song that has begun is played to its end
        if (character.SkillTask != null)
        {
            Stand(now);
            return true;
        }

        var (health, mana) = Missing(character);
        if (BotMusicRules.IsEnough(_songs, _wanted switch { BotTune.Health => health, BotTune.Mana => mana, _ => health + mana }, now, _until))
        {
            End(character);
            return false;
        }

        if (character.IsInBattle || _songs == 0 && distance > StartDistance)
        {
            // Still fighting or on the way to the player
            if (now < _waitUntil)
                return false;
            if (character.IsInBattle)
            {
                End(character);
                return false;
            }
        }

        Stand(now);
        _tune = BotMusicRules.Choose(_wanted, health, mana, _number);
        if (!TakeInstrument(character, BotMusicRules.InstrumentOf(_tune)))
        {
            bot.Social.Tell(listener, _tune == BotTune.Mana ? "I have no flute and no room or money for one" : "I have no lute and no room or money for one");
            End(character);
            return false;
        }

        Play(character);
        return IsBusy;
    }

    /// <summary>
    /// Ends the music, also in the middle of a song, and puts the bot's own instrument back on
    /// </summary>
    public void End(Character character)
    {
        if (_listener == null)
            return;

        _listener = null;
        bot.Mover.PauseUntil(default);
        if (character == null)
            return;

        if (character.SkillTask is EndChannelingTask channel && IsMusic(character, channel.Skill.Template.Id))
        {
            var tlId = channel.Skill.TlId;
            var objId = character.ObjId;
            // Field order of CSStopCastingPacket
            bot.Send<CSStopCastingPacket>(stream =>
            {
                stream.Write(tlId);
                stream.Write((ushort)0); // plot
                stream.WriteBc(objId);
            });
        }

        var own = _ownInstrument;
        _ownInstrument = 0;
        if (own != 0 && character.Inventory.Bag.Items.FirstOrDefault(item => item?.Id == own) is { } instrument)
            PutOn(character, instrument);
    }

    public void Reset()
    {
        _listener = null;
        _ownInstrument = 0;
    }

    private void Stand(DateTime now) => bot.Mover.PauseUntil(now + TimeSpan.FromSeconds(2));

    private static Item Worn(Character character) => character.Inventory.Equipment.GetItemBySlot((int)EquipmentItemSlot.Musical);

    private static bool IsMusic(Character character, uint skillId) => Worn(character)?.Template.UseSkillId == skillId;

    /// <summary>What everybody of the party within earshot misses, the bot included</summary>
    private static (int Health, int Mana) Missing(Character character)
    {
        int health = 0, mana = 0;
        var team = TeamManager.Instance.GetActiveTeamByUnit(character.Id);
        foreach (var member in team?.Members.Select(member => member?.Character) ?? [character])
        {
            if (member is not { IsOnline: true, IsDead: false } || member.Transform.InstanceId != character.Transform.InstanceId || member.GetDistanceTo(character) > Reach)
                continue;

            health += BotMusicRules.Missing(member.Hpp);
            mana += BotMusicRules.Missing(BotBrain.ManaPercent(member));
        }

        return (health, mana);
    }

    /// <summary>
    /// Puts the right instrument on, one from the bag or a plain one it pays for
    /// </summary>
    private bool TakeInstrument(Character character, ItemCategory category)
    {
        bool IsRight(Item item) => item?.Template is { UseSkillId: > 0 } template && (ItemCategory)template.CategoryId == category && template.LevelRequirement <= character.Level;

        var worn = Worn(character);
        if (IsRight(worn))
            return true;

        var bag = character.Inventory.Bag;
        var instrument = bag.Items.FirstOrDefault(IsRight);
        if (instrument == null)
        {
            var id = category == ItemCategory.Flute ? PlainFlute : PlainLute;
            var price = ItemManager.Instance.GetTemplate(id)?.Price ?? 0;
            if (bag.FreeSlotCount < 1 || character.Money < price || !bag.AcquireDefaultItem(ItemTaskType.StoreBuy, id, 1))
                return false;

            if (price > 0)
                character.SubtractMoney(SlotType.Inventory, price, ItemTaskType.StoreBuy);
            Interlocked.Increment(ref s_bought);
            instrument = bag.Items.FirstOrDefault(IsRight);
        }

        if (instrument == null || !PutOn(character, instrument))
            return false;

        if (_ownInstrument == 0 && worn != null)
            _ownInstrument = worn.Id;
        return true;
    }

    private bool PutOn(Character character, Item instrument)
    {
        var itemId = instrument.Id;
        var wornId = Worn(character)?.Id ?? 0;
        var fromSlot = (byte)instrument.Slot;
        bot.Send<CSSwapItemsPacket>(stream =>
        {
            stream.Write(itemId);
            stream.Write(wornId);
            stream.Write((byte)SlotType.Inventory);
            stream.Write(fromSlot);
            stream.Write((byte)SlotType.Equipment);
            stream.Write((byte)EquipmentItemSlot.Musical);
        });
        return Worn(character)?.Id == itemId;
    }

    private void Play(Character character)
    {
        var template = SkillManager.Instance.GetSkillTemplate(Worn(character).Template.UseSkillId);
        if (template == null || character.Cooldowns.CheckCooldown(template.Id))
            return;

        var result = new Skill(template, character).Use(character, new SkillCasterUnit(character.ObjId), new SkillCastUnitTarget(character.ObjId),
            SkillObject.GetByType(SkillObjectType.None), false, out _);
        if (result == SkillResult.Success)
        {
            _songs++;
            Interlocked.Increment(ref s_songs);
            return;
        }

        _nextCheck = DateTime.UtcNow + TimeSpan.FromSeconds(2);
        if (Interlocked.Increment(ref s_refused) <= 10)
            Logger.Info($"Bot {bot.Name} could not play skill {template.Id}: {result}");
        if (++_refusals >= 5)
            End(character);
    }
}
