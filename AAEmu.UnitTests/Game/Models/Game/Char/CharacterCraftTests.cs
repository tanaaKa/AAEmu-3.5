using System.Runtime.CompilerServices;

using AAEmu.Game.Models.Game;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Crafts;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Containers;
using AAEmu.UnitTests.Utils.Mocks;

namespace AAEmu.UnitTests.Game.Models.Game.Char;

public class CharacterCraftTests
{
    private static Inventory EmptyInventory()
    {
        var inventory = (Inventory)RuntimeHelpers.GetUninitializedObject(typeof(Inventory));
        typeof(Inventory).GetProperty(nameof(Inventory._itemContainers))!.SetValue(inventory, new Dictionary<SlotType, ItemContainer>());
        return inventory;
    }

    [Test]
    [Arguments(2, false)]
    [Arguments(3, true)]
    public async Task MissingFor_RecipeThatTakesMoney_LooksIntoThePurse(int money, bool enough)
    {
        var character = new CharacterMock { Money = money };
        character.Inventory = EmptyInventory();

        var missing = new CharacterCraft(character).MissingFor(new Craft { MoneyCost = 3 });

        await Assert.That(missing).IsEqualTo(enough ? null : ErrorMessageType.NotEnoughMoney);
    }

    [Test]
    public async Task MissingFor_MaterialNotInTheBag_IsRefused()
    {
        var character = new CharacterMock { Money = 100 };
        character.Inventory = EmptyInventory();
        var craft = new Craft { CraftMaterials = [new CraftMaterial { ItemId = 8343, Amount = 6 }] };

        await Assert.That(new CharacterCraft(character).MissingFor(craft)).IsEqualTo(ErrorMessageType.NotEnoughRequiredItem);
    }
}
