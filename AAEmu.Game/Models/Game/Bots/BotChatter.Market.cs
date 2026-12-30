using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Models.Game.Auction;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Chat;

namespace AAEmu.Game.Models.Game.Bots;

/// <summary>Something a bot would buy at the auction house if somebody put it up</summary>
/// <param name="Count">How many pieces it needs</param>
/// <param name="Price">What it pays for all of them, in copper</param>
public record BotWish(uint ItemId, string Item, int Count, long Price)
{
    /// <summary>The number and the name, the way it is written in chat</summary>
    public string Wares => Count > 1 ? $"{Count} {Item}" : Item;
}

/// <summary>
/// The part of <see cref="BotChatter"/> in which bots use the trade channel and the one for finding a group for what they
/// really sell, need and plan, see <see cref="BotMarketLines"/>
/// </summary>
public partial class BotChatter
{
    /// <summary>How long a short answer of a player still counts for the last call for a group</summary>
    private static readonly TimeSpan s_callOpen = TimeSpan.FromMinutes(3);

    /// <summary>How long a bot that asked for something in a channel leaves the next call to others</summary>
    private static readonly TimeSpan s_askAgainAfter = TimeSpan.FromMinutes(12);

    /// <summary>How long a bot that asked a player for an invite waits for it</summary>
    private static readonly TimeSpan s_inviteWait = TimeSpan.FromMinutes(2);

    private static readonly TimeSpan s_wishInterval = TimeSpan.FromSeconds(60);

    /// <summary>A call for a group that a player can answer</summary>
    /// <param name="Caller">Who whispers the player back</param>
    /// <param name="IsLooking">Whether the caller wants to be invited itself</param>
    private sealed record GroupCall(Bot Caller, ChatType Type, DateTime At, bool IsLooking);

    /// <summary>When the next bot may write about its own business, for every channel and group of zones</summary>
    private static readonly Dictionary<(ChatType Type, uint Group), DateTime> s_nextBusinessAt = [];

    /// <summary>When the next bot may ask for something, for every channel and group of zones</summary>
    private static readonly Dictionary<(ChatType Type, uint Group), DateTime> s_nextNeedAt = [];
    private static readonly List<GroupCall> s_calls = [];
    private static int s_offers;
    private static int s_wants;
    private static int s_groupCalls;

    private volatile BotWish _wish;
    private DateTime _nextWishAt;
    private DateTime _nextAskAt;
    private DateTime _awaitsInviteUntil;

    /// <summary>Whether the bot asked a player for an invite a moment ago and makes no other plans</summary>
    internal bool AwaitsInvite => DateTime.UtcNow < _awaitsInviteUntil;

    private static string MarketDiagnostics => $"{s_offers} offers, {s_wants} times asked for wares, {s_groupCalls} calls for a group";

    private static bool HasReader(Character character, ChatType type) => s_onlinePlayers.Exists(player => player.IsOnline && CanHear(player, character, type));

    /// <summary>
    /// Whether the bot may write about its own business in a channel now. A player has to be there to read it, and bots of
    /// the same place take turns.
    /// </summary>
    private static bool TakeBusinessTurn(Character character, ChatType type, DateTime now)
    {
        if (!Config.Chatter || !HasReader(character, type))
            return false;

        lock (s_lock)
        {
            var place = (type, GroupOf(character));
            if (s_nextBusinessAt.TryGetValue(place, out var next) && now < next)
                return false;

            s_nextBusinessAt[place] = now + TimeSpan.FromSeconds(Math.Max(0, Config.ChatBusinessGapSeconds));
            return true;
        }
    }

    private List<Bot> OthersIn(Character character, ChatType type) => OnlineBots().Where(other => other != bot && CanHear(other.Character, character, type)).ToList();

    /// <summary>
    /// Has the bot start a written conversation about its own business
    /// </summary>
    /// <param name="others">Who else can take part</param>
    /// <returns>Seconds until the last line, or null when nothing fits</returns>
    private double? Discuss(DateTime now, ChatType type, IReadOnlyList<BotDialogue> dialogues, List<Bot> others, Dictionary<string, string> slots)
    {
        var cast = new List<Bot> { bot };
        cast.AddRange(PickSome(others, type, MostVoices - 1));
        if (BotConversation.Play(dialogues, cast.Select(one => one.Social.Chatter.Voice).ToList(), slots, Random.Shared, s_memory, false) is not { } turns)
            return null;

        Perform(now, type, cast, turns);
        return turns[^1].At;
    }

    #region Trade

    /// <summary>
    /// Tells the trade channel what the bot just put on the auction house
    /// </summary>
    internal void Advertise(Character character, string item, long price)
    {
        var random = Random.Shared;
        var now = DateTime.UtcNow;
        if (IsFocused || !IsReadable(item) || random.Next(100) >= Config.AuctionAdvertPercent || !TakeBusinessTurn(character, ChatType.Trade, now))
            return;

        var slots = Slots(character, null);
        slots["item"] = item;
        slots["price"] = BotChatLines.FormatPrice(price);
        slots.Remove("less");
        if (Discuss(now + TimeSpan.FromSeconds(random.Next(5, 30)), ChatType.Trade, BotMarketLines.Selling, OthersIn(character, ChatType.Trade), slots) != null)
            Interlocked.Increment(ref s_offers);
    }

    /// <summary>
    /// Has the bot mention something it bought at the auction house, mostly when it came from a player
    /// </summary>
    internal void TellBought(Character character, string item, long price, string seller, bool fromPlayer)
    {
        var random = Random.Shared;
        var now = DateTime.UtcNow;
        if (IsFocused || !IsReadable(item) || !IsReadable(seller) || random.Next(100) >= (fromPlayer ? Config.AuctionAdvertPercent : Config.AuctionAdvertPercent / 4)
            || !TakeBusinessTurn(character, ChatType.Trade, now))
            return;

        var slots = new Dictionary<string, string> { ["item"] = item, ["price"] = BotChatLines.FormatPrice(price), ["name"] = seller };
        Speak(now, ChatType.Trade, BotMarketLines.Bought, slots, 4, 15);
    }

    /// <summary>
    /// Has a bot ask for what it needs. A bot that wants to buy something asks in trade chat, one that hunts alone looks for a group.
    /// </summary>
    private void UpdateNeeds(Character character, DateTime now)
    {
        if (now >= _nextWishAt)
        {
            _nextWishAt = now + s_wishInterval + TimeSpan.FromSeconds(Random.Shared.Next(20));
            _wish = BotTrader.WishOf(bot, character, now);
        }

        if (now < _nextAskAt || bot.Brain.Target != null)
            return;

        if (_wish is { } wish && TakeNeedTurn(character, ChatType.Trade, Config.ChatWantedIntervalSeconds, now))
        {
            _nextAskAt = now + s_askAgainAfter;
            var slots = Slots(character, null);
            slots["item"] = wish.Item;
            slots["wares"] = wish.Wares;
            slots["price"] = BotChatLines.FormatPrice(wish.Price);
            slots.Remove("less");
            if (Discuss(now, ChatType.Trade, BotMarketLines.Wanted, OthersIn(character, ChatType.Trade), slots) != null)
                Interlocked.Increment(ref s_wants);
        }
        else if (BotGroups.LooksForGroup(bot, character) && TakeNeedTurn(character, ChatType.GroupFind, Config.ChatLookForGroupIntervalSeconds, now))
        {
            _nextAskAt = now + s_askAgainAfter;
            var slots = GroupSlots(character, [bot]);
            if (Discuss(now, ChatType.GroupFind, BotMarketLines.Alone, OthersIn(character, ChatType.GroupFind), slots) != null)
                RememberCall(ChatType.GroupFind, now, true);
        }
    }

    /// <summary>
    /// Whether it is the turn of the next bot to ask for something in this channel and place
    /// </summary>
    private static bool TakeNeedTurn(Character character, ChatType type, int interval, DateTime now)
    {
        if (interval <= 0)
            return false;

        lock (s_lock)
        {
            var place = (type, GroupOf(character));
            var isKnown = s_nextNeedAt.TryGetValue(place, out var next);
            if (isKnown && now < next)
                return false;

            // Nobody asks in the second a player comes to a place
            if (!isKnown || !HasReader(character, type))
            {
                s_nextNeedAt[place] = now + TimeSpan.FromSeconds(Random.Shared.Next(15, 45));
                return false;
            }

            if (!TakeBusinessTurn(character, type, now))
                return false;

            s_nextNeedAt[place] = now + NextTalk(interval, now);
            return true;
        }
    }

    /// <summary>
    /// Has a bot answer a player who sells what it looks for or looks for what is on the auction house
    /// </summary>
    /// <returns>False when the line is no offer or nobody has a use for it</returns>
    private static bool AnswerOffer(Character sender, ChatType type, string message, DateTime now)
    {
        var offer = BotChatLines.OfferIn(message);
        if (offer == BotChatOffer.None)
            return false;

        var listeners = OnlineBots().Where(other => CanHear(other.Character, sender, type)).ToList();
        if (listeners.Count == 0)
            return false;

        var slots = new Dictionary<string, string> { ["name"] = sender.Name };
        Bot speaker = null;
        IReadOnlyList<string> lines = null;
        if (offer == BotChatOffer.Sells)
        {
            speaker = PickOne(listeners.Where(other => other.Social.Chatter._wish is { } wanted && BotChatLines.Mentions(message, wanted.Item)).ToList(), type);
            if (speaker?.Social.Chatter._wish is { } wish)
            {
                (slots["item"], slots["price"]) = (wish.Item, BotChatLines.FormatPrice(wish.Price));
                lines = BotMarketLines.NeedsThat;
            }
        }
        else if (FindLot(sender, message, now) is var (lot, item))
        {
            var owner = listeners.Find(other => other.CharacterId == lot.ClientId);
            speaker = owner ?? PickOne(listeners, type);
            (slots["item"], slots["price"]) = (item, BotChatLines.FormatPrice(lot.DirectMoney));
            lines = owner != null ? BotMarketLines.SellsThat : BotMarketLines.SeenThat;
        }

        if (lines == null || BotChatLines.PickFresh(lines, slots, Random.Shared, s_memory) is not { } text)
            return false;

        speaker.Social.Chatter.Schedule(now + TimeSpan.FromSeconds(Random.Shared.Next(3, 9)), type, null, text, true);
        Interlocked.Increment(ref s_saidReplies);
        return true;
    }

    /// <summary>The cheapest lot of an item that is named in a message</summary>
    private static (AuctionLot Lot, string Item)? FindLot(Character asker, string message, DateTime now)
    {
        (AuctionLot Lot, string Item)? best = null;
        foreach (var lot in AuctionManager.Instance.AuctionLots.Values)
        {
            if (lot.Item?.Template is not { } template || lot.DirectMoney <= 0 || lot.ClientId == asker.Id || lot.EndTime <= now.AddMinutes(1)
                || lot.DirectMoney >= best?.Lot.DirectMoney)
                continue;

            var name = LocalizationManager.Instance.Get("items", "name", template.Id, template.Name);
            if (IsReadable(name) && BotChatLines.Mentions(message, name))
                best = (lot, name);
        }

        return best;
    }

    #endregion

    #region Groups

    /// <summary>
    /// The values for a call for a group, with what everybody who takes part can do
    /// </summary>
    private Dictionary<string, string> GroupSlots(Character character, IReadOnlyList<Bot> cast)
    {
        var slots = Slots(character, null);
        for (var i = 0; i < cast.Count; i++)
        {
            if (cast[i].Character is not { } one)
                continue;

            var letter = (char)('a' + i);
            slots[$"{letter}_role"] = RoleName(cast[i].Party.Role(one));
            slots[$"{letter}_level"] = one.Level.ToString();
            if (BotBuildRules.ClassOf(BotBuilds.TreesOf(one))?.Name is { } name)
                slots[$"{letter}_class"] = name;
        }

        return slots;
    }

    private static string RoleName(BotRole role) => role switch
    {
        BotRole.Tank => "tank",
        BotRole.Healer => "healer",
        _ => "dps"
    };

    /// <summary>
    /// Has a leader and the bots it wants to take along find each other in the channel for groups
    /// </summary>
    /// <returns>Seconds until they have agreed, or null when no player would read it</returns>
    internal static double? FindEachOther(Bot leader, IReadOnlyList<Bot> members, DateTime now)
    {
        if (leader.Character is not { } character || members.Count == 0 || !TakeBusinessTurn(character, ChatType.GroupFind, now))
            return null;

        // Sometimes one of the others asks first
        var cast = new List<Bot> { leader, members[0] };
        var isAsked = Random.Shared.Next(100) < 35;
        if (isAsked)
            cast.Reverse();
        if (members.Count > 1)
            cast.Add(members[1]);

        var opener = cast[0].Social.Chatter;
        if (cast[0].Character is not { } first)
            return null;

        var dialogues = isAsked ? BotMarketLines.Joining[cast.Count] : BotMarketLines.Forming[cast.Count];
        var turns = BotConversation.Play(dialogues, cast.Select(one => one.Social.Chatter.Voice).ToList(), opener.GroupSlots(first, cast), Random.Shared, s_memory, false);
        if (turns == null)
            return null;

        Perform(now, ChatType.GroupFind, cast, turns);
        leader.Social.Chatter.RememberCall(ChatType.GroupFind, now, false);
        return turns[^1].At;
    }

    /// <summary>
    /// Has the leader of an outing look for more people in the channel for groups, on top of the call to its faction
    /// </summary>
    /// <param name="zone">Where they meet</param>
    internal void CallForOuting(Character character, List<Bot> members, string name, int minLevel, string zone)
    {
        var now = DateTime.UtcNow;
        RememberCall(ChatType.Ally, now, false);
        if (!Config.Chatter || !HasReader(character, ChatType.GroupFind))
            return;

        var slots = Slots(character, null);
        slots["event"] = name;
        slots["level"] = minLevel.ToString();
        slots["zone"] = zone;
        var others = members.Where(other => other != bot && CanHear(other.Character, character, ChatType.GroupFind)).ToList();
        if (Discuss(now + TimeSpan.FromSeconds(Random.Shared.Next(6, 15)), ChatType.GroupFind, BotMarketLines.Outing, others, slots) != null)
            RememberCall(ChatType.GroupFind, now, false);
    }

    private void RememberCall(ChatType type, DateTime now, bool isLooking)
    {
        Interlocked.Increment(ref s_groupCalls);
        lock (s_lock)
        {
            s_calls.RemoveAll(call => now - call.At > s_callOpen || call.Caller == bot && call.Type == type);
            s_calls.Add(new GroupCall(bot, type, now, isLooking));
        }
    }

    /// <summary>
    /// Has the bot that called for a group last whisper a player who answers it in the channel
    /// </summary>
    /// <returns>False when nobody called or the line is no answer</returns>
    private static bool AnswerCall(Character sender, ChatType type, string message, DateTime now)
    {
        if (!BotOutingRules.AnswersCall(message))
            return false;

        List<GroupCall> calls;
        lock (s_lock)
            calls = s_calls.Where(call => call.Type == type && now - call.At <= s_callOpen).OrderByDescending(call => call.At).ToList();

        foreach (var call in calls)
        {
            if (call.Caller.Character is { } caller && call.Caller.IsOnline && CanHear(caller, sender, type)
                && call.Caller.Social.Chatter.AnswerJoiner(caller, sender, message, call.IsLooking, now))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Whispers a player who answered a call of this bot
    /// </summary>
    /// <param name="isLooking">Whether the bot wants to be invited by the player</param>
    /// <returns>False when the bot has no use for the player any more</returns>
    private bool AnswerJoiner(Character character, Character sender, string message, bool isLooking, DateTime now)
    {
        var slots = Slots(character, sender.Name);
        IReadOnlyList<string> lines;
        if (isLooking)
        {
            if (TeamManager.Instance.GetActiveTeamByUnit(sender.Id) is { IsParty: true } full && full.MembersCount() >= BotGroups.PartySize
                || !bot.Social.CanAnswerGroupCall(character, sender))
                return false;

            // From near by the bot walks over, from far away it comes once it is invited
            if (character.Transform.InstanceId == sender.Transform.InstanceId && Distance(character, sender) <= Config.GroupFinderRadius)
                bot.Social.AnswerGroupCall(sender, now);
            _awaitsInviteUntil = now + s_inviteWait;
            lines = BotMarketLines.InviteMe;
        }
        else if ((bot.Brain.Outing.Ask(character, sender, message, now, slots) ?? BotGroups.Ask(bot, character, sender, message, slots)) is { } answer)
        {
            lines = BotChatLines.JoinAnswers[answer];
        }
        else
        {
            return false;
        }

        Schedule(now + TimeSpan.FromSeconds(Random.Shared.Next(2, 5)), ChatType.Whisper, sender.Name, BotChatLines.Pick(lines, slots, Random.Shared), isToThePoint: true);
        Interlocked.Increment(ref s_saidReplies);
        return true;
    }

    /// <summary>
    /// Whispers a player that nothing comes of the group it wanted to join
    /// </summary>
    internal void CallOff(Character player)
    {
        var text = BotChatLines.Pick(BotMarketLines.CalledOff, new Dictionary<string, string> { ["name"] = player.Name }, Random.Shared);
        Schedule(DateTime.UtcNow + TimeSpan.FromSeconds(1), ChatType.Whisper, player.Name, text, isToThePoint: true);
        Interlocked.Increment(ref s_saidReplies);
    }

    /// <summary>
    /// Has the bot write that it is on its way to a player who looks for a group
    /// </summary>
    private void TellOnMyWay(Character character, Character player, ChatType type, DateTime now)
    {
        var slots = SlotsFor(character, player);
        slots["role"] = RoleName(bot.Party.Role(character));
        Speak(now, type, BotMarketLines.OnMyWay, slots, 2, 6);
        Interlocked.Increment(ref s_saidReplies);
    }

    #endregion
}
