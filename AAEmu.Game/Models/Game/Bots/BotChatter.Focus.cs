using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Chat;
using AAEmu.Game.Models.Game.Faction;
using AAEmu.Game.Models.Game.NPChar;
using AAEmu.Game.Models.Game.Units;

namespace AAEmu.Game.Models.Game.Bots;

/// <summary>
/// The part of <see cref="BotChatter"/> for bots in a group with a player. They leave small talk to the others and only speak
/// about what the group does, see <see cref="BotPartyFocusLines"/>.
/// </summary>
public partial class BotChatter
{
    /// <summary>How far a bot looks around for what the group could do, in meters</summary>
    private const float SightRadius = 60f;

    /// <summary>Monsters this near count as standing together, in meters</summary>
    private const float CrowdRadius = 30f;

    /// <summary>How often a second one answers, in percent</summary>
    private const int SecondAnswerPercent = 35;

    private static readonly TimeSpan s_companyInterval = TimeSpan.FromSeconds(1);

    /// <summary>How long the last fight is worth talking about</summary>
    private static readonly TimeSpan s_mobMemory = TimeSpan.FromMinutes(2);

    private static long s_companyLookedAt;
    private static volatile HashSet<uint> s_inCompany = [];
    private static int s_saidInGroup;

    /// <summary>Whether the bot is in a party or raid with a player and leaves small talk to others</summary>
    public bool IsFocused => Config.ChatPartyFocus && InCompany().Contains(bot.CharacterId);

    /// <summary>Has the next question about groups look again instead of using what is known</summary>
    private static void ForgetCompany() => Interlocked.Exchange(ref s_companyLookedAt, 0);

    /// <summary>
    /// Everybody who is in a group with a player. Looked up for all bots at once, there are few players and many bots.
    /// </summary>
    private static HashSet<uint> InCompany()
    {
        var now = DateTime.UtcNow.Ticks;
        var lookedAt = Interlocked.Read(ref s_companyLookedAt);
        if (now - lookedAt < s_companyInterval.Ticks || Interlocked.CompareExchange(ref s_companyLookedAt, now, lookedAt) != lookedAt)
            return s_inCompany;

        var found = new HashSet<uint>();
        foreach (var player in WorldManager.Instance.GetAllCharacters())
        {
            if (!player.IsOnline || BotManager.IsBot(player) || TeamManager.Instance.GetActiveTeamByUnit(player.Id) is not { } team)
                continue;

            foreach (var member in team.Members)
            {
                if (member?.Character is { } character)
                    found.Add(character.Id);
            }
        }

        s_inCompany = found;
        return found;
    }

    /// <summary>
    /// The bots that may answer a line. Those in a group with a player only listen to that group.
    /// </summary>
    private static List<Bot> Listeners(Character sender, ChatType type)
    {
        var isNear = type == ChatType.White || IsGroupChat(type);
        return AllOnlineBots().Where(other => CanHear(other.Character, sender, type)
            && (!other.Social.Chatter.IsFocused || (isNear && AreTogether(other.Character, sender, false)))).ToList();
    }

    /// <summary>
    /// What a bot in a group with a player answers
    /// </summary>
    /// <param name="isWhisper">A whisper always gets an answer</param>
    private static IReadOnlyList<string> FocusedReply(Character character, BotChatTopic topic, Character sender, bool isWhisper)
    {
        if (isWhisper && !AreTogether(character, sender, false))
            return BotPartyFocusLines.Busy;
        return BotPartyFocusLines.Replies.GetValueOrDefault(topic) ?? (isWhisper ? BotPartyFocusLines.Unsure : null);
    }

    private Dictionary<string, string> FocusedSlots(Character character, string name) =>
        new(StringComparer.Ordinal) { ["name"] = name, ["role"] = RoleName(bot.Party.Role(character)) };

    /// <summary>
    /// Has the bot say in its group what it does against an enemy
    /// </summary>
    /// <param name="cast">The skill it is about</param>
    internal void OnTactic(Character character, BotPartyMoment moment, Unit enemy, Skills.Templates.SkillTemplate cast)
    {
        if (!Config.Chatter || enemy == null || cast == null)
            return;

        var foe = NameOf(enemy);
        var skill = LocalizationManager.Instance.Get("skills", "name", cast.Id);
        var slots = new Dictionary<string, string>(StringComparer.Ordinal);
        if (foe != null)
            slots["foe"] = foe;
        if (IsReadable(skill))
            slots["skill"] = skill;
        _party.OnTactic(character, moment, slots, DateTime.UtcNow);
    }

    private static string NameOf(Unit unit)
    {
        var name = unit is Npc npc ? LocalizationManager.Instance.Get("npcs", "name", npc.TemplateId) : unit?.Name;
        return IsReadable(name) ? name : null;
    }

    /// <summary>
    /// Has some bots of a group talk about what the group does right now
    /// </summary>
    /// <param name="last">What the group talked about last</param>
    /// <returns>What it was about, null when there is nothing to say</returns>
    internal BotPartySubject? TalkAboutTask(Character character, ChatType type, List<Character> members, BotPartySubject? last, DateTime now)
    {
        var player = bot.Social.Leader is { } leader && !BotManager.IsBot(leader) ? leader : members.Find(member => !BotManager.IsBot(member));
        if (player == null || player.Transform.InstanceId != character.Transform.InstanceId)
            return null;

        var random = Random.Shared;
        var situation = Look(character, player, members, now);
        if (BotPartyFocusRules.Pick(BotPartyFocusRules.Subjects(situation), last, random) is not { } subject)
            return null;

        var slots = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["lead"] = player.Name,
            ["name"] = situation.Weary,
            ["mob"] = situation.Mob,
            ["foe"] = subject == BotPartySubject.Boss ? situation.Foe : situation.CrowdName,
            ["count"] = situation.Crowd.ToString(),
            ["quest"] = situation.Quest?.Name,
            ["prey"] = situation.Quest?.Prey,
            ["prize"] = situation.Quest?.Prize,
            ["left"] = situation.Quest?.Left.ToString(),
            ["tank"] = members.Append(character).FirstOrDefault(member => BotParty.RoleOf(member) == BotRole.Tank)?.Name,
            ["healer"] = members.Append(character).FirstOrDefault(member => BotParty.RoleOf(member) == BotRole.Healer)?.Name
        };

        // Nobody speaks of itself by name
        var thread = BotChatLines.PickThread(BotPartyFocusLines.Talk[subject], WithoutSelf(slots, bot.Name), random, s_memory, out var opener);
        if (thread == null)
            return null;

        SayInGroup(now, type, opener);
        var others = members.Select(member => BotManager.Instance.GetBot(member.Name)).Where(other => other?.Character is { IsDead: false } && other != bot).ToList();
        var count = random.Next(100) < SecondAnswerPercent ? 2 : 1;
        var said = new HashSet<string>(StringComparer.Ordinal) { opener };
        foreach (var other in BotChatLines.Shuffled(others, random).Take(count))
        {
            now += TimeSpan.FromSeconds(2 + random.NextDouble() * 4);
            if (BotChatLines.Pick(thread.Answers, WithoutSelf(slots, other.Name), random, said.Contains) is not { } answer)
                continue;

            said.Add(answer);
            other.Social.Chatter.SayInGroup(now, type, answer);
        }

        return subject;
    }

    private void SayInGroup(DateTime at, ChatType type, string text)
    {
        Schedule(at, type, null, text, isToThePoint: true);
        Interlocked.Increment(ref s_saidInGroup);
    }

    private static Dictionary<string, string> WithoutSelf(Dictionary<string, string> slots, string name) =>
        slots.Where(slot => slot.Value != name).ToDictionary(slot => slot.Key, slot => slot.Value, StringComparer.Ordinal);

    /// <summary>
    /// What there is around a group that it could talk about
    /// </summary>
    private BotPartySituation Look(Character character, Character player, List<Character> members, DateTime now)
    {
        var foes = WorldManager.GetAround<Npc>(character, SightRadius)
            .Where(npc => !npc.IsDead && character.GetRelationStateTo(npc) == RelationState.Hostile).ToList();
        var boss = foes.Where(npc => BotPartyFocusRules.IsBoss(npc.Template.NpcGradeId)).OrderBy(npc => character.GetDistanceTo(npc)).FirstOrDefault();
        var crowd = foes.Where(npc => character.GetDistanceTo(npc) <= CrowdRadius).ToList();
        var crowdName = crowd.GroupBy(npc => npc.TemplateId).OrderByDescending(group => group.Count()).Select(group => NameOf(group.First())).FirstOrDefault();

        var all = members.Append(character).ToList();
        var weary = all.Where(member => !member.IsDead && member.GetDistanceTo(character) <= SightRadius)
            .Select(member => (Name: member.Name, Percent: Math.Min(member.Hpp, BotBrain.ManaPercent(member)))).Where(member => member.Percent < BotPartyFocusRules.WearyPercent)
            .OrderBy(member => member.Percent).Select(member => member.Name).FirstOrDefault();

        var mob = now - _foughtAt < s_mobMemory && IsReadable(_lastMob) ? _lastMob : null;
        var near = foes.Select(npc => npc.TemplateId).ToHashSet();
        return new BotPartySituation(NameOf(boss), crowd.Count, crowdName, weary, mob, all.Exists(member => BotParty.RoleOf(member) == BotRole.Healer),
            all.Exists(member => BotParty.RoleOf(member) == BotRole.Tank), all.Count) { Quest = QuestAround(player, near) };
    }

    /// <summary>
    /// The quest of a player that wants something from the monsters around, one that is not done yet if there is any
    /// </summary>
    private static BotPartyQuest QuestAround(Character player, HashSet<uint> near)
    {
        if (near.Count == 0)
            return null;

        BotPartyQuest done = null;
        foreach (var quest in player.Quests.ActiveQuests.Values.ToList())
        {
            var name = LocalizationManager.Instance.Get("quest_contexts", "name", quest.TemplateId);
            if (!IsReadable(name) || BotQuester.HuntAround(player, quest, near) is not { } hunt)
                continue;

            if (hunt.Left == 0)
            {
                done ??= new BotPartyQuest(name, null, null, 0);
                continue;
            }

            var prey = hunt.Task.TargetId == 0 ? null : LocalizationManager.Instance.Get("npcs", "name", hunt.Task.TargetId);
            var prize = hunt.Task.ItemId == 0 ? null : LocalizationManager.Instance.Get("items", "name", hunt.Task.ItemId);
            if (IsReadable(prey) || IsReadable(prize))
                return new BotPartyQuest(name, IsReadable(prey) ? prey : null, IsReadable(prize) ? prize : null, hunt.Left);
        }

        return done;
    }
}
