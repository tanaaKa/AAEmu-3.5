using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Packets.C2G;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.DoodadObj;

using NLog;

namespace AAEmu.Game.Models.Game.Bots;

/// <summary>
/// The choices a bot makes about crime, kept apart from the game so they can be tested
/// </summary>
public static class BotJusticeRules
{
    /// <summary>
    /// Whether a bot is one of those that steal crops
    /// </summary>
    /// <param name="crimePoints">A wanted bot stops, as this server has no court that could clear its name again</param>
    public static bool IsThief(string botName, int percent, int crimePoints)
    {
        return crimePoints < CrimeManager.WantedCrimePointThreshold && BotGrowthRules.Lot(botName, 6) < percent;
    }

    /// <summary>
    /// Whether a thief takes a plant that is not its own
    /// </summary>
    /// <param name="ownerIsBot">Null when the owner is not online, so nobody can tell</param>
    public static bool MaySteal(bool thief, bool ownedByCharacter, uint ownerId, uint characterId, bool? ownerIsBot, bool robPlayers)
    {
        if (!thief || !ownedByCharacter || ownerId == 0 || ownerId == characterId)
            return false;

        return robPlayers || ownerIsBot == true;
    }
}

/// <summary>
/// Has a bot report the footprints and bloodstains it walks past. The 3.5 server has neither trials nor a jail,
/// so the arrests, jury seats and sentences that bots of the 1.2 server know do not exist here.
/// </summary>
public class BotJustice(Bot bot)
{
    private static Logger Logger { get; } = LogManager.GetCurrentClassLogger();

    private static readonly TimeSpan s_checkInterval = TimeSpan.FromSeconds(30);
    private static int s_reports;

    private DateTime _nextCheck;
    private readonly HashSet<uint> _seenEvidence = [];

    private static BotsConfig Config => AppConfiguration.Instance.Bots;

    /// <summary>For /bot info</summary>
    public static string Diagnostics => $"{s_reports} crimes reported";

    public void Reset()
    {
        _seenEvidence.Clear();
    }

    /// <summary>
    /// Called on every decision tick, before anything else the bot does
    /// </summary>
    public void Update(Character character, DateTime now)
    {
        if (!Config.Justice || now < _nextCheck || character.IsInBattle || character.IsDead)
            return;
        _nextCheck = now + s_checkInterval;

        try
        {
            ReportEvidence(character);
        }
        catch (Exception e)
        {
            Logger.Warn(e, $"Bot {bot.Name} had trouble with the justice system");
        }
    }

    private void ReportEvidence(Character character)
    {
        if (!Config.ReportCrimes || Config.ReportCrimePercent <= 0)
            return;

        foreach (var doodad in WorldManager.GetAround<Doodad>(character, Config.ReportCrimeRadius))
        {
            if (doodad.OwnerType != DoodadOwnerType.Character || doodad.OwnerId == 0 || doodad.OwnerId == character.Id)
                continue;
            if (doodad.CurrentFuncs == null || !doodad.CurrentFuncs.Any(func => func.FuncType == "DoodadFuncEvidenceItemLoot"))
                continue;

            // One look at each piece of evidence, whether the bot reports it or walks on
            if (!_seenEvidence.Add(doodad.ObjId))
                continue;
            if (_seenEvidence.Count > 200)
                _seenEvidence.Clear();
            if (Random.Shared.Next(100) >= Config.ReportCrimePercent)
                continue;

            var objId = doodad.ObjId;
            // Field order of CSReportCrimePacket
            bot.Send<CSReportCrimePacket>(stream =>
            {
                stream.WriteBc(objId);
                stream.Write(0u);
                stream.Write(0u);
                stream.Write(0u);
                stream.Write("");
            });
            Interlocked.Increment(ref s_reports);
            return;
        }
    }
}
