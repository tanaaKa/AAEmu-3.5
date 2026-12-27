using System.Collections;
using AAEmu.Commons.Network;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.Quests;
using AAEmu.Game.Models.Game.Quests.Static;

namespace AAEmu.UnitTests.Game.Core.Packets.G2C;

public class QuestPacketWireFormatTests
{
    [Test]
    public async Task CompletedQuests_TwoBlocks_WritesEachIndexWith16Bits()
    {
        CompletedQuest[] blocks =
        [
            new(39) { Body = new BitArray(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }) },
            new(96) { Body = new BitArray(new byte[] { 9, 10, 11, 12, 13, 14, 15, 16 }) }
        ];

        var payload = new SCCompletedQuestsPacket(blocks).Write(new PacketStream()).GetBytes();

        await Assert.That(Convert.ToHexString(payload)).IsEqualTo("02000000" + "27000102030405060708" + "6000090A0B0C0D0E0F10");
    }

    [Test]
    public async Task QuestContextFailed_WritesQuestIdThenReason()
    {
        var payload = new SCQuestContextFailedPacket(2531, QuestStatusFailed.AlreadyCompleted).Write(new PacketStream()).GetBytes();

        await Assert.That(Convert.ToHexString(payload)).IsEqualTo("E3090000" + "1B");
    }
}
