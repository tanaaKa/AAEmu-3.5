namespace AAEmu.Game.Models.Game.Bots
{
    public partial class BotsConfig
    {
        /// <summary>
        /// Bots take part in what this server has of a justice system, which is reporting crimes
        /// </summary>
        public bool Justice { get; set; } = true;

        /// <summary>
        /// Bots report footprints and bloodstains they come across
        /// </summary>
        public bool ReportCrimes { get; set; } = true;

        /// <summary>
        /// How many of every hundred pieces of evidence a bot walks past it reports
        /// </summary>
        public int ReportCrimePercent { get; set; } = 30;

        /// <summary>
        /// How close a bot has to be to evidence to report it, in meters
        /// </summary>
        public float ReportCrimeRadius { get; set; } = 12f;

        /// <summary>
        /// How many of every hundred bots steal crops that others planted on open ground
        /// </summary>
        public int ThiefPercent { get; set; } = 5;

        /// <summary>
        /// Bots steal from players as well, not only from other bots
        /// </summary>
        public bool ThievesRobPlayers { get; set; }

        /// <summary>
        /// Bots react when the zone they are in goes to war
        /// </summary>
        public bool WarZones { get; set; } = true;

        /// <summary>
        /// How many of every hundred bots that do not fight players leave a zone at war
        /// </summary>
        public int WarZoneLeavePercent { get; set; } = 60;

        /// <summary>
        /// Bots above this level stay in a zone at war whatever their nature
        /// </summary>
        public int WarZoneStayAboveLevel { get; set; } = 45;
    }
}
