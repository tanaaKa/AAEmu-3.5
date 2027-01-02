using AAEmu.Game.Models.Game.Units;

namespace AAEmu.UnitTests.Game.Models.Game.Units;

public class PlayerCooldownTests
{
    private static readonly DateTime s_now = new(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    [Test]
    public async Task Begin_OnlyThatPlayerRestsUntilTheEnd()
    {
        var cooldown = new PlayerCooldown();

        await Assert.That(cooldown.Begin(1, s_now, 15)).IsTrue();
        await Assert.That(cooldown.IsActive(1, s_now.AddMinutes(14))).IsTrue();
        await Assert.That(cooldown.IsActive(1, s_now.AddMinutes(15))).IsFalse();
        await Assert.That(cooldown.IsActive(2, s_now)).IsFalse();
    }

    [Test]
    public async Task Begin_Again_MakesItLongerButNeverShorter()
    {
        var cooldown = new PlayerCooldown();
        cooldown.Begin(1, s_now, 15);

        await Assert.That(cooldown.Begin(1, s_now.AddMinutes(5), 15)).IsFalse();
        await Assert.That(cooldown.Left(1, s_now.AddMinutes(5))).IsEqualTo(TimeSpan.FromMinutes(15));

        cooldown.Begin(1, s_now.AddMinutes(5), 1);
        await Assert.That(cooldown.Left(1, s_now.AddMinutes(5))).IsEqualTo(TimeSpan.FromMinutes(15));
    }

    [Test]
    public async Task Begin_WithoutMinutes_DoesNothing()
    {
        var cooldown = new PlayerCooldown();

        await Assert.That(cooldown.Begin(1, s_now, 0)).IsFalse();
        await Assert.That(cooldown.IsActive(1, s_now)).IsFalse();
        await Assert.That(cooldown.All(s_now).Count).IsEqualTo(0);
    }
}
