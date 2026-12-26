using AAEmu.Commons.Network;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Templates;

namespace AAEmu.UnitTests.Game.Models.Game.Items;

public class EquipItemLunastoneTests
{
    [Test]
    public async Task InstalledLunastone_SurvivesWritingAndReading()
    {
        const uint Lunastone = 28001;
        // The enchanting skill sets the rune of the item
        var item = new EquipItem(1, new WeaponTemplate { Id = 5 }, 1) { RuneId = Lunastone };
        var stream = new PacketStream();
        item.WriteDetails(stream);

        var copy = new EquipItem(2, new WeaponTemplate { Id = 5 }, 1);
        copy.ReadDetails(new PacketStream(stream.GetBytes()));

        await Assert.That(item.LunaStone).IsEqualTo(Lunastone);
        await Assert.That(copy.LunaStone).IsEqualTo(Lunastone);
        await Assert.That(copy.RuneId).IsEqualTo(Lunastone);
    }
}
