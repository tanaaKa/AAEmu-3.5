using AAEmu.Game.Models.Game.DoodadObj;
using AAEmu.Game.Models.Game.DoodadObj.Funcs;
using AAEmu.Game.Models.Game.DoodadObj.Templates;

namespace AAEmu.UnitTests.Game.Models.Game.DoodadObj;

public class DoodadFuncFinalTests
{
    [Test]
    [Arguments(5000, 1000)]
    [Arguments(-5, -10)]
    [Arguments(0, 0)]
    public async Task Use_TimesTheWrongWayRound_StillRemovesTheDoodad(int minTime, int maxTime)
    {
        var doodad = new RemovableDoodad { Template = new DoodadTemplate() };

        new DoodadFuncFinal { MinTime = minTime, MaxTime = maxTime }.Use(null, doodad);

        await Assert.That(doodad.Removed).IsTrue();
    }

    private sealed class RemovableDoodad : Doodad
    {
        public bool Removed { get; private set; }

        public override void Delete() => Removed = true;
    }
}
