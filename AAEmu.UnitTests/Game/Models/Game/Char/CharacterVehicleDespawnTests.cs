using System.Reflection;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Units;
using AAEmu.UnitTests.Utils.Mocks;

namespace AAEmu.UnitTests.Game.Models.Game.Char;

public class CharacterVehicleDespawnTests
{
    [Test]
    public async Task HandleDeferredVehicleDespawn_OfflineOwner_DropsCargoBeforeRemoval()
    {
        var character = new CharacterMock();
        var actions = new List<string>();
        var slave = new RecordingSlave(actions);

        character.HandleDeferredVehicleDespawn(slave, () => actions.Add("remove"));

        await Assert.That(slave.DropCalls).IsEqualTo(1);
        await Assert.That(string.Join(",", actions)).IsEqualTo("drop,remove");
    }

    [Test]
    public async Task HandleDeferredVehicleDespawn_OnlineOwner_KeepsCargo()
    {
        var character = new CharacterMock();
        SetIsOnline(character, true);
        var actions = new List<string>();
        var slave = new RecordingSlave(actions);

        character.HandleDeferredVehicleDespawn(slave, () => actions.Add("remove"));

        await Assert.That(slave.DropCalls).IsEqualTo(0);
        await Assert.That(string.Join(",", actions)).IsEqualTo("remove");
    }

    private static void SetIsOnline(Character character, bool value)
    {
        var backingField = typeof(Character).GetField("_isOnline", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingFieldException(typeof(Character).FullName, "_isOnline");
        backingField.SetValue(character, value);
    }

    private sealed class RecordingSlave(List<string> actions) : Slave
    {
        public int DropCalls { get; private set; }

        public override bool DropCarriedTradePacks()
        {
            DropCalls++;
            actions.Add("drop");
            return true;
        }
    }
}
