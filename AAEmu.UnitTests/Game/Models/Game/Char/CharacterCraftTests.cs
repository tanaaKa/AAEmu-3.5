using System.Runtime.CompilerServices;

using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Connections;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game;
using AAEmu.Game.Models.Game.Bots;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Crafts;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Containers;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Skills.Static;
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

    [Test]
    public async Task RefuseCast_LevelTooLow_TellsThePlayerAndEndsTheCraft()
    {
        var sent = new List<GamePacket>();
        var character = new CharacterMock { Connection = new GameConnection(new BotSession { SkipEncoding = true, PacketObserver = sent.Add }) };
        var crafting = new CharacterCraft(character) { IsCrafting = true };

        crafting.RefuseCast(8000016, new SkillCasterUnit(1), new SkillCastDoodadTarget { ObjId = 2 }, SkillResult.UrkLevel, 0);

        var written = sent.OfType<SCSkillStartedPacket>().Single().Write(new PacketStream()).GetBytes();
        await Assert.That(written[^2..]).IsEquivalentTo(new byte[] { 1, (byte)SkillResult.UrkLevel });
        await Assert.That(crafting.IsCrafting).IsFalse();
    }
}
