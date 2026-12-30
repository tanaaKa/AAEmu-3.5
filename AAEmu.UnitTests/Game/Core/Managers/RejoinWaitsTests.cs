using AAEmu.Game.Core.Managers;

namespace AAEmu.UnitTests.Game.Core.Managers;

public class RejoinWaitsTests
{
    [Test]
    public async Task Start_HoldsOnlyThisKindForADay()
    {
        var stored = new List<(uint, RejoinKind)>();
        var waits = new RejoinWaits { Store = (id, kind, _) => stored.Add((id, kind)) };

        waits.Start(7, RejoinKind.Guild);

        await Assert.That(waits.GetRemaining(7, RejoinKind.Guild, DateTime.UtcNow).TotalHours).IsBetween(23.9, 24);
        await Assert.That(waits.GetRemaining(7, RejoinKind.Family, DateTime.UtcNow)).IsEqualTo(TimeSpan.Zero);
        await Assert.That(waits.GetRemaining(8, RejoinKind.Guild, DateTime.UtcNow)).IsEqualTo(TimeSpan.Zero);
        await Assert.That(waits.GetRemaining(7, RejoinKind.Guild, DateTime.UtcNow.AddHours(25))).IsEqualTo(TimeSpan.Zero);
        await Assert.That(stored.Single()).IsEqualTo((7u, RejoinKind.Guild));
    }

    [Test]
    public async Task Clear_LetsTheCharacterJoinAgain()
    {
        var waits = new RejoinWaits { Store = (_, _, _) => throw new InvalidOperationException("no database") };

        waits.Start(7, RejoinKind.Family);
        waits.Clear(7);

        await Assert.That(waits.GetRemaining(7, RejoinKind.Family, DateTime.UtcNow)).IsEqualTo(TimeSpan.Zero);
    }
}
