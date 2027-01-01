using AAEmu.Commons.Network;
using AAEmu.Game.Models.Game.Features;

namespace AAEmu.UnitTests.Game.Models.Game.Features;

public class FeatureSetTests
{
    [Test]
    public async Task TheftLevel_Set_ChangesOnlyItsTwoBytes()
    {
        var before = new FeatureSet().Write();
        var after = new FeatureSet { TheftLevel = 20 }.Write();

        await Assert.That(after[2 + 2]).IsEqualTo((byte)20);
        await Assert.That(after[2 + 3]).IsEqualTo((byte)20);
        await Assert.That(Enumerable.Range(0, before.Length).Where(i => before[i] != after[i])).IsEquivalentTo([4, 5]);
    }
}

file static class FeatureSetExtensions
{
    /// <summary>The bytes behind their length of two bytes</summary>
    public static byte[] Write(this FeatureSet features)
    {
        var stream = new PacketStream();
        features.Write(stream);
        return stream.GetBytes();
    }
}
