using System.Drawing;
using AAEmu.Commons.Network;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Scripts.Commands;

namespace AAEmu.UnitTests.Game.Core.Packets.G2C;

/// <summary>
/// The client logged "sc error; cur=419" and "not enough buffer for name" for every announcement.
/// Its window script takes the type, the color, the time, the message and the name.
/// </summary>
public class SCNoticeMessagePacketTests
{
    [Test]
    [Arguments("", "0000")]
    [Arguments("GM", "0200" + "474D")]
    public async Task Write_EndsWithTheNameOfTheSender(string name, string expectedName)
    {
        var body = new SCNoticeMessagePacket(3, Color.FromArgb(255, 255, 140, 90), 2500, "Hi", name)
            .Write(new PacketStream()).GetBytes();

        await Assert.That(Convert.ToHexString(body)).IsEqualTo("03" + "0800" + "4646464638433541" + "C4090000" + "0200" + "4869" + expectedName);
    }

    [Test]
    public async Task Write_WithoutOpacityAndTime_FillsBothIn()
    {
        var body = new SCNoticeMessagePacket(3, Color.FromArgb(0, 0, 255, 0), 0, "Hi").Write(new PacketStream());

        body.ReadByte();
        await Assert.That(body.ReadString()).IsEqualTo("FF00FF00");
        await Assert.That(body.ReadInt32()).IsEqualTo(1100);
    }

    [Test]
    [Arguments("Event starts now", 3, 0, "Event starts now")]
    [Arguments("2 hours until the restart", 3, 0, "2 hours until the restart")]
    [Arguments("3 minutes", 3, 0, "3 minutes")]
    [Arguments("3 red 2500 Event starts now", 3, 2500, "Event starts now")]
    [Arguments("1 red 2500 Event starts now", 2, 2500, "Event starts now")]
    public async Task Announce_ReadsTheArguments(string line, int type, int time, string message)
    {
        var result = Announce.ReadArguments(line.Split(' '));

        await Assert.That((int)result.Type).IsEqualTo(type);
        await Assert.That(result.VisibleTime).IsEqualTo(time);
        await Assert.That(result.Message).IsEqualTo(message);
    }
}
