using AAEmu.Commons.Network;
using AAEmu.Commons.Network.Core;
using AAEmu.Game.Core.Network.Connections;
using AAEmu.Game.Core.Network.Login;

namespace AAEmu.UnitTests.Game.Core.Network.Login;

public class LoginProtocolHandlerTests
{
    private const ushort Opcode = 0x7F0;

    /// <summary>Two packets, the first with the bytes AA BB and the second with CC</summary>
    private static readonly byte[] s_twoPackets = [0x04, 0x00, 0xF0, 0x07, 0xAA, 0xBB, 0x03, 0x00, 0xF0, 0x07, 0xCC];

    private readonly ISession _session = Mock.Of<ISession>().Object;

    [Test]
    public async Task OnReceive_PacketSplitAcrossReads_IsReadOnceWhereverItIsCut()
    {
        for (var cut = 1; cut < s_twoPackets.Length; cut++)
        {
            var connection = new LoginConnection(_session);
            var handler = new LoginProtocolHandler();
            handler.RegisterPacket(Opcode, typeof(ReadPacket));
            ReadPacket.Contents.Value = [];

            handler.OnReceive(connection, s_twoPackets, 0, cut);
            handler.OnReceive(connection, s_twoPackets, cut, s_twoPackets.Length - cut);

            await Assert.That(string.Join(" ", ReadPacket.Contents.Value)).IsEqualTo("AABB CC");
            await Assert.That(connection.LastPacket).IsNull();
        }
    }

    public class ReadPacket() : LoginPacket(Opcode)
    {
        public static AsyncLocal<List<string>> Contents { get; } = new();

        public override void Read(PacketStream stream)
        {
            Contents.Value.Add(Convert.ToHexString(stream.ReadBytes(stream.Count - stream.Pos)));
        }
    }
}
