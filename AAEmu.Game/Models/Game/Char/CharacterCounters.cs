using AAEmu.Game.Models.Game.Crime;

using MySql.Data.MySqlClient;

namespace AAEmu.Game.Models.Game.Char;

public partial class Character
{
    public int ArrestCount { get; set; }
    public int AcceptGuiltyCount { get; set; }
    public int AcceptTrialCount { get; set; }
    public int NotGuiltyCount { get; set; }
    public int GuiltyCount { get; set; }
    public int EvidenceReportedCount { get; set; }
    public int BotReportedCount { get; set; }
    public int ReportedAsBotCount { get; set; }

    /// <summary>Minutes in jail that a trial left open, set at login when the character left in the middle of one</summary>
    public int OfflineGuiltyTime { get; set; }
    public CourtRoomRegion OfflineGuiltyRegion { get; set; }

    private void LoadCounters(MySqlDataReader reader)
    {
        ArrestCount = reader.GetInt32("arrest_count");
        AcceptGuiltyCount = reader.GetInt32("accept_guilty_count");
        AcceptTrialCount = reader.GetInt32("accept_trial_count");
        NotGuiltyCount = reader.GetInt32("not_guilty_count");
        GuiltyCount = reader.GetInt32("guilty_count");
        EvidenceReportedCount = reader.GetInt32("evidence_reported_count");
        BotReportedCount = reader.GetInt32("bot_reported_count");
        ReportedAsBotCount = reader.GetInt32("reported_as_bot_count");
        OfflineGuiltyTime = reader.GetInt32("offline_guilty_time");
        OfflineGuiltyRegion = (CourtRoomRegion)reader.GetInt32("offline_guilty_region");
    }
}
