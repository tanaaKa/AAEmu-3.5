using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game.Expeditions;

namespace AAEmu.UnitTests.Game.Models.Game.Expeditions;

public class ExpeditionProgressTests
{
    private static readonly DateTime s_now = new(2026, 12, 27, 12, 0, 0, DateTimeKind.Utc);

    private static readonly ExpeditionLevel[] s_levels =
    [
        new(1, 0, 0, 15777, 0, 0), new(2, 100, 50, 15778, 38658, 1), new(3, 1000, 0, 15779, 38659, 1)
    ];

    [Test]
    public async Task AddExp_StopsAtTheLimitOfTheDay()
    {
        var progress = new ExpeditionProgress();
        progress.Restore(2, 100, 0, s_now);

        await Assert.That(progress.AddExp(40, s_now, s_levels)).IsEqualTo(40u);
        await Assert.That(progress.AddExp(40, s_now, s_levels)).IsEqualTo(10u);
        await Assert.That(progress.AddExp(40, s_now, s_levels)).IsEqualTo(0u);
        await Assert.That(progress.AddExp(40, s_now.AddDays(1), s_levels)).IsEqualTo(40u);
        await Assert.That(progress.Exp).IsEqualTo(190u);
    }

    [Test]
    public async Task AddExp_StopsAtTheHighestLevel()
    {
        var progress = new ExpeditionProgress();
        progress.Restore(3, 990, 0, s_now);

        await Assert.That(progress.AddExp(40, s_now, s_levels)).IsEqualTo(10u);
        await Assert.That(progress.AddExp(40, s_now, s_levels)).IsEqualTo(0u);
    }

    [Test]
    public async Task TryRaise_NeedsTheExperienceAndTheNextLevel()
    {
        var progress = new ExpeditionProgress();
        progress.AddExp(99, s_now, s_levels);

        await Assert.That(progress.TryRaise(s_levels[1], true)).IsFalse();
        await Assert.That(progress.TryRaise(s_levels[2], false)).IsFalse();
        progress.AddExp(1, s_now, s_levels);
        await Assert.That(progress.TryRaise(s_levels[1], true)).IsTrue();
        await Assert.That(progress.Level).IsEqualTo(2u);
    }

    [Test]
    public async Task TryRaise_WithoutExperience_FillsItUp()
    {
        var progress = new ExpeditionProgress();

        await Assert.That(progress.TryRaise(s_levels[1], false)).IsTrue();
        await Assert.That(progress.Exp).IsEqualTo(100u);
    }

    [Test]
    public async Task TakeChange_ReturnsEveryChangeOnce()
    {
        var progress = new ExpeditionProgress();
        await Assert.That(progress.TakeChange()).IsNull();

        progress.AddExp(5, s_now, s_levels);

        await Assert.That(progress.TakeChange()?.Exp).IsEqualTo(5u);
        await Assert.That(progress.TakeChange()).IsNull();
    }
}
