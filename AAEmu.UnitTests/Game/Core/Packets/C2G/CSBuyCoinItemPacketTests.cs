using AAEmu.Game.Core.Packets.C2G;
using AAEmu.Game.Models.Game.DoodadObj;
using AAEmu.Game.Models.Game.DoodadObj.Funcs;

namespace AAEmu.UnitTests.Game.Core.Packets.C2G;

public class CSBuyCoinItemPacketTests
{
    private static readonly DoodadFuncPurchase s_design = new() { ItemId = 21167, Count = 1, CoinItemId = 23633, CoinCount = 15 };

    [Test]
    [Arguments(11693u, 14569u, true)]
    [Arguments(11694u, 14569u, false)] // Offer of another object or phase
    [Arguments(11693u, 23942u, false)] // Limited purchase with a skill of its own
    public async Task OfferOf_OnlySellsWhatTheObjectOffersNow(uint group, uint skill, bool expected)
    {
        var func = new DoodadFunc { GroupId = group, SkillId = skill };

        await Assert.That(CSBuyCoinItemPacket.OfferOf(func, s_design, 11693) != null).IsEqualTo(expected);
    }

    [Test]
    public async Task OfferOf_WithoutAPriceInCoins_IsRefused()
    {
        var func = new DoodadFunc { GroupId = 11693, SkillId = 14569 };

        await Assert.That(CSBuyCoinItemPacket.OfferOf(func, new DoodadFuncPurchase { ItemId = 16473 }, 11693)).IsNull();
        await Assert.That(CSBuyCoinItemPacket.OfferOf(func, new DoodadFuncUse(), 11693)).IsNull();
        await Assert.That(CSBuyCoinItemPacket.OfferOf(null, null, 11693)).IsNull();
    }
}
