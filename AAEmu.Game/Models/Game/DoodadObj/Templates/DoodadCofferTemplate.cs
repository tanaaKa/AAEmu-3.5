using AAEmu.Game.Models.Game.DoodadObj.Funcs;

namespace AAEmu.Game.Models.Game.DoodadObj.Templates;

public class DoodadCofferTemplate : DoodadTemplate
{
    public int Capacity { get; set; }

    /// <summary>Only set for chests that nobody but the owner can open</summary>
    public DoodadFuncPrivateCoffer PrivateCoffer { get; set; }
}
