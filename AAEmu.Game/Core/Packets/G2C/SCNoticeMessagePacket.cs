using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;
using System.Drawing;

namespace AAEmu.Game.Core.Packets.G2C;

/// <summary>
/// A text in the middle of the screen, which the client also writes into the chat.
/// The client puts "|c", the color, the name with a colon and the message together.
/// It shows only the types 2 and 3.
/// </summary>
public class SCNoticeMessagePacket : GamePacket
{

    //Initialize
    private readonly string _message = "";
    private readonly byte _type = 3;
    private readonly string _color = "FF80FF80";
    private readonly int _vistime = 1000;
    private readonly string _name = "";

    public SCNoticeMessagePacket(byte type, Color ARGBColor, int vistime, string message, string name = "") : base(SCOffsets.SCNoticeMessagePacket, 5)
    {
        // Set Opacity to max if none was provided
        if (ARGBColor.A <= 0)
            ARGBColor = Color.FromArgb(0xFF, ARGBColor.R, ARGBColor.G, ARGBColor.B);
        // if no visible time set, generate automatic timing
        if (vistime <= 0)
            vistime = 1000 + message.Length * 50;
        _type = type;
        _color = ARGBColor.ToArgb().ToString("X8");
        _vistime = vistime;
        _message = message;
        _name = name;
    }

    public override PacketStream Write(PacketStream stream)
    {
        stream.Write(_type); // noticeType
        stream.Write(_color); // ARGB color value
        stream.Write(_vistime); // visibleTime (Miliseconds)
        stream.Write(_message);
        stream.Write(_name); // sender, shown in front of the message unless it is empty

        return stream;
    }
}
