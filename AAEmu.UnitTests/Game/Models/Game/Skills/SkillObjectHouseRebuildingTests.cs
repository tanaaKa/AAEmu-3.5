using AAEmu.Commons.Network;
using AAEmu.Game.Models.Game.Skills;

namespace AAEmu.UnitTests.Game.Models.Game.Skills;

public class SkillObjectHouseRebuildingTests
{
    [Test]
    public async Task ReadFrom_KnowsTheDesignAndEchoesNothing()
    {
        var stream = new PacketStream(BitConverter.GetBytes(433u));

        var skillObject = SkillObject.ReadFrom(stream, 8) as SkillObjectHouseRebuilding;

        await Assert.That(skillObject?.HousingId).IsEqualTo(433u);
        await Assert.That(skillObject!.Write(new PacketStream()).GetBytes()).IsEquivalentTo(new byte[] { 0 });
    }

    [Test]
    public async Task ReadFrom_ShortBody_HasNoDesign()
    {
        var skillObject = SkillObject.ReadFrom(new PacketStream([1, 2]), 8) as SkillObjectHouseRebuilding;

        await Assert.That(skillObject?.HousingId).IsEqualTo(0u);
    }
}
