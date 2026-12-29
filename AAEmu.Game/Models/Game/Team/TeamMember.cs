using AAEmu.Commons.Network;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Utils;

namespace AAEmu.Game.Models.Game.Team;

public class TeamMember(Character character = null) : PacketMarshaler
{
    public Character Character { get; set; } = character;
    public MemberRole Role { get; set; } = MemberRole.Undecided;
    public bool HasGoneRoundRobin { get; set; } = false;
    public DiceBidRuleKind DiceBidRule { get; set; } = DiceBidRuleKind.Default;

    public override PacketStream Write(PacketStream stream)
    {
        stream.Write(Character.Id);
        stream.Write(Character.Name);
        stream.Write((byte)Character.Race);
        stream.Write((byte)Character.Gender);
        stream.Write(Character.Level);
        stream.Write((byte)Role);
        stream.WriteBc(Character.ObjId);
        stream.Write(Character.HeirLevel);
        return stream;
    }

    /// <summary>
    /// Writes the 50 bytes about a member that SCTeamRemoteMembersExPacket and
    /// SCTeamMemberDisconnectedPacket share. The object id is not part of it,
    /// SCRefreshTeamMemberPacket tells the client that.
    /// </summary>
    public PacketStream WritePerson(PacketStream stream)
    {
        stream.Write(Character.Id);                                         // uint   (4)
        stream.Write(Character.Transform.ZoneId);                           // uint   (4) - zi, zone id
        stream.Write(Character.Transform.InstanceId);                       // uint   (4) - zi, instance id
        stream.Write(Character.Level);                                      // byte   (1)
        stream.Write(Character.Hp);                                         // int    (4)
        stream.Write(Character.MaxHp);                                      // int    (4)
        stream.Write(Character.Mp);                                         // int    (4)
        stream.Write(Character.MaxMp);                                      // int    (4)
        stream.WritePosition(Character.Transform.World.Position);           // bytes  (9)
        stream.Write((double)Character.Transform.World.Rotation.Z.RadToDeg()); // double (8) - angZ
        stream.Write((byte)Character.Ability1);                             // byte   (1)
        stream.Write((byte)Character.Ability2);                             // byte   (1)
        stream.Write((byte)Character.Ability3);                             // byte   (1)
        stream.Write(!Character.IsOnline);                                  // bool   (1) - isOffline
        return stream;                                                      // total: 50 bytes
    }
}
