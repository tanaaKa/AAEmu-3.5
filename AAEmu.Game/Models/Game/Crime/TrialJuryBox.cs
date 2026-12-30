using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.DoodadObj;

namespace AAEmu.Game.Models.Game.Crime;

public class TrialJuryBox
{
    public TrialCourtRoom CourtRoom { get; set; }
    public Doodad Seat { get; set; }

    /// <summary>The number the client knows the seat by, counted from 0</summary>
    public int SeatId { get; set; }

    /// <summary>How often the juror was asked to sit down</summary>
    public int SeatCalls { get; set; }

    /// <summary>Whether the juror sat down once. Whoever gets up after that may stand.</summary>
    public bool WasSeated { get; set; }
    public Character JuryMember { get; set; }
    public bool ConfirmTestimony { get; set; }
    public int SelectedSentence { get; set; }
}
