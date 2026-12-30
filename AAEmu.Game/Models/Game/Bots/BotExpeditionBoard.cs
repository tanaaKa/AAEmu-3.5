using AAEmu.Game.Core.Managers;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Expeditions;

using NLog;

namespace AAEmu.Game.Models.Game.Bots;

/// <summary>
/// Bot guilds put notices on the recruitment board and take in the players who apply. Bots without a guild apply to the guilds of players.
/// </summary>
internal static class BotExpeditionBoard
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    private static readonly TimeSpan s_pause = TimeSpan.FromSeconds(60);

    /// <summary>An answer right after applying would not look like somebody read it</summary>
    private static readonly TimeSpan s_thinkingTime = TimeSpan.FromSeconds(45);

    private const int NoticeDays = 9;

    /// <summary>More open applications of bots than this would bury those of players</summary>
    private const int MaxBotApplications = 3;

    private static readonly string[] s_notices =
    [
        "Active guild, all levels welcome. We quest, craft and run packs together.",
        "Looking for relaxed people. No drama, no schedule, plenty of help.",
        "Need a crew for sea trade? So do we. Apply and bring a harpoon.",
        "We farm, we fish, we argue about mounts. Join us.",
        "Rift every day, dungeons when enough of us are on. Newcomers are fine.",
        "Small guild that wants to grow. Ask us anything, somebody always answers.",
        "Crafters wanted. We pool materials and share what we make.",
        "PvP on weekends, farming the rest of the week. Level does not matter.",
        "If you like long rides with a pack on your back, this is your guild.",
        "We help with quests and gear. All we ask is that you say hello.",
        "Returning players welcome, half of us came back too.",
        "Guild missions daily. Do your part and the levels come quickly.",
        "Healers get a hug. Everybody else gets a spot in the raid.",
        "Quiet guild chat, busy guild. Good for people who just want to play."
    ];

    private static readonly string[] s_memos =
    [
        "Hi, I am on most days and like doing missions.",
        "Looking for people to run packs with.",
        "I can heal if you need one.",
        "Got tired of playing alone. Room for one more?",
        "I mostly craft, happy to share what I make.",
        "Your notice sounded friendly, so here I am.",
        "Can bring my own ship. It only sank twice.",
        "Still learning my class, but I show up on time.",
        "I farm a lot and need somebody to talk to meanwhile.",
        "Saw your guild around and would like to join.",
        "Up for dungeons, rifts and bad jokes.",
        "No big plans, I just want a nice guild."
    ];

    private static DateTime s_next;

    /// <param name="now"></param>
    /// <param name="led">Guilds led by bots, with a bot who is online and may take in members</param>
    /// <param name="unguilded">Bots who are online and would join a guild</param>
    /// <param name="botIds">All bots</param>
    internal static void Keep(DateTime now, IReadOnlyList<(Expedition Expedition, Character Officer)> led, IReadOnlyList<Character> unguilded, HashSet<uint> botIds)
    {
        if (now < s_next || !ExpeditionBoard.Enabled)
            return;
        s_next = now + s_pause;

        var board = ExpeditionBoard.Instance;
        var hasNewNotice = false;
        foreach (var (expedition, officer) in led)
        {
            // One notice a minute is enough, they are written to the database
            if (!hasNewNotice && board.GetNotice((uint)expedition.Id, now) == null)
            {
                hasNewNotice = true;
                var interest = 1 << Random.Shared.Next(6) | 1 << Random.Shared.Next(6);
                board.PutNotice(expedition, interest, NoticeDays, s_notices[Random.Shared.Next(s_notices.Length)]);
            }

            var waiting = board.GetApplications((uint)expedition.Id).Where(application => now - application.AppliedAt > s_thinkingTime)
                .Select(application => application.CharacterId).ToList();
            if (waiting.Count > 0)
                board.Accept(officer, waiting);
        }

        ApplyToPlayers(now, board, unguilded, botIds);
    }

    private static void ApplyToPlayers(DateTime now, ExpeditionBoard board, IReadOnlyList<Character> unguilded, HashSet<uint> botIds)
    {
        if (unguilded.Count == 0 || Random.Shared.Next(3) != 0)
            return;

        foreach (var notice in board.GetNotices(now))
        {
            if (board.FindExpedition(notice.ExpeditionId) is not { } expedition || botIds.Contains(expedition.OwnerId) ||
                board.GetApplications(notice.ExpeditionId).Count(application => botIds.Contains(application.CharacterId)) >= MaxBotApplications)
                continue;

            var side = ExpeditionManager.SideOf(expedition.MotherId);
            var fitting = unguilded.Where(bot => ExpeditionManager.SideOf(bot.Faction) == side).ToList();
            if (fitting.Count == 0)
                continue;

            var applicant = fitting[Random.Shared.Next(fitting.Count)];
            if (board.Apply(applicant, notice.ExpeditionId, s_memos[Random.Shared.Next(s_memos.Length)]))
                Logger.Info($"Bot {applicant.Name} applied to {expedition.Name}");
        }
    }
}
