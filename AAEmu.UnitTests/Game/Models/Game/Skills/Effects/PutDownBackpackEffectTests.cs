using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Templates;
using AAEmu.Game.Models.Game.Skills.Effects;

namespace AAEmu.UnitTests.Game.Models.Game.Skills.Effects;

public class PutDownBackpackEffectTests
{
    [Test]
    [Arguments(BackpackType.TradePack, 0u, true)] // The elk calf of quest 3840
    [Arguments(BackpackType.TradePack, 14706u, false)]
    [Arguments(BackpackType.Glider, 0u, false)]
    public async Task LacksDropSkill_OnlyForTradePacksWithoutASkill(BackpackType type, uint useSkillId, bool expected)
    {
        var item = new Item { Template = new BackpackTemplate { BackpackType = type, UseSkillId = useSkillId } };

        await Assert.That(PutDownBackpackEffect.LacksDropSkill(item)).IsEqualTo(expected);
        await Assert.That(PutDownBackpackEffect.LacksDropSkill(null)).IsFalse();
    }
}
