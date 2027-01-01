using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Models.Game.DoodadObj;
using AAEmu.Game.Models.Game.World;

namespace AAEmu.UnitTests.Game.Core.Managers.World;

public class AreaTriggerManagerTests
{
    private readonly AreaTriggerManager _manager = new();

    [Test]
    public async Task AddAreaTrigger_FromManyThreads_LeavesNoEmptyPlace()
    {
        for (var round = 0; round < 50; round++)
        {
            var doodad = new Doodad();
            Parallel.For(0, 64, _ => _manager.AddAreaTrigger(new AreaTrigger { Source = doodad }));

            await Assert.That(doodad.AttachAreaTriggers.Count).IsEqualTo(64);
            await Assert.That(doodad.AttachAreaTriggers.Contains(null)).IsFalse();
        }
    }

    [Test]
    public async Task AddAreaTrigger_OtherObjectMarksThePlace_BelongsToItsSource()
    {
        var source = new Doodad();
        var neighbour = new Doodad();
        var trigger = new AreaTrigger { Source = source, Owner = neighbour };

        _manager.AddAreaTrigger(trigger);

        await Assert.That(source.AttachAreaTriggers).Contains(trigger);
        await Assert.That(neighbour.AttachAreaTriggers.Count).IsEqualTo(0);
    }

    [Test]
    public async Task RemoveAreaTriggersOf_SeveralAreas_EndsEachOnce()
    {
        var source = new Doodad();
        var trigger = new AreaTrigger { Source = source };
        _manager.AddAreaTrigger(trigger);
        _manager.AddAreaTrigger(new AreaTrigger { Source = source });

        _manager.RemoveAreaTriggersOf(source);

        await Assert.That(source.AttachAreaTriggers.Count).IsEqualTo(0);
        await Assert.That(trigger.TryClose()).IsFalse();
    }

    [Test]
    public async Task RemoveAreaTrigger_Null_DoesNotThrow()
    {
        await Assert.That(() => _manager.RemoveAreaTrigger(null)).ThrowsNothing();
    }
}
