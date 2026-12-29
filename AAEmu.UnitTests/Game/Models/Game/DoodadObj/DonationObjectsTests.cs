using AAEmu.Game.Models.Game.DoodadObj;

namespace AAEmu.UnitTests.Game.Models.Game.DoodadObj;

public class DonationObjectsTests
{
    [Test]
    public async Task SetKinds_TracksSwitchedObjectsButBuildsUpOnlyThoseWithDonations()
    {
        var objects = new DonationObjects();

        objects.SetKinds([10], [20], new[] { (Owner: 10u, Target: 11u), (Owner: 20u, Target: 21u) }.ToLookup(pair => pair.Owner, pair => pair.Target));

        foreach (var templateId in new uint[] { 10, 11, 20, 21 })
            await Assert.That(objects.Includes(templateId)).IsTrue();
        await Assert.That(objects.Includes(12)).IsFalse();
        await Assert.That(objects.IsBuiltUp(10)).IsTrue();
        await Assert.That(objects.IsBuiltUp(11)).IsFalse();
    }
}
