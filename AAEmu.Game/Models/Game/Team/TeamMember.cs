using AAEmu.Commons.Network;
using AAEmu.Game.Models.Game.Char;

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
    /// Writes what SCTeamRemoteMembersExPacket and SCTeamMemberDisconnectedPacket tell about a member.
    /// The order and the sizes are those of the reader in the 3.5 client. The object id is not part of it,
    /// SCRefreshTeamMemberPacket tells the client that.
    /// </summary>
    public PacketStream WritePerson(PacketStream stream)
    {
        stream.Write(Character.Id);                               // type
        stream.Write(Character.Transform.ZoneId);                 // zi, first half
        stream.Write(Character.Transform.InstanceId);             // zi, second half
        stream.Write(Character.Level);                            // level
        stream.Write(Character.HeirLevel);                        // heirLevel
        stream.WritePisc(Character.Hp, Character.MaxHp, Character.Mp, Character.MaxMp);
        stream.WritePosition(Character.Transform.World.Position); // 9 bytes
        stream.Write((byte)Character.Ability1);                   // ability
        stream.Write((byte)Character.Ability2);
        stream.Write((byte)Character.Ability3);
        stream.Write((byte)Character.HighAbility1);               // highAbility
        stream.Write((byte)Character.HighAbility2);
        stream.Write((byte)Character.HighAbility3);
        stream.Write(!Character.IsOnline);                        // isOffline
        stream.Write((byte)DiceBidRule);                          // diceBidRule
        return stream;
    }
}
