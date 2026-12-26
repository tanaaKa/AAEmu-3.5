using System.Reflection;

using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.DoodadObj;
using AAEmu.UnitTests.Utils.Mocks;

namespace AAEmu.UnitTests.Game.Models.Game.DoodadObj;

public class DoodadCofferTests
{
    [Test]
    public async Task OpenedBy_OpenerLeftTheGame_TheChestIsFreeAgain()
    {
        var opener = new CharacterMock { Id = 1 };
        SetIsOnline(opener, true);
        var chest = new DoodadCoffer { OpenedBy = opener };

        await Assert.That(chest.OpenedBy).IsSameReferenceAs(opener);

        SetIsOnline(opener, false);
        await Assert.That(chest.OpenedBy).IsNull();
    }

    private static void SetIsOnline(Character character, bool value) =>
        typeof(Character).GetField("_isOnline", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(character, value);
}
