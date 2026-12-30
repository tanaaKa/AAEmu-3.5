using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.StaticValues;

namespace AAEmu.Game.Models.Game.Chat;

public class ChatChannel
{
    private readonly Lock _membersLock = new();
    private readonly List<Character> _members = [];

    /// <summary>
    /// Chat channel type
    /// </summary>
    public ChatType ChatType { get; init; } = ChatType.White;

    /// <summary>
    /// Extra channel info (like zone, partyId, etc...)
    /// </summary>
    public short SubType { get; init; }

    /// <summary>
    /// Faction Id for this channel if needed
    /// </summary>
    public FactionsEnum Faction { get; init; } = 0;

    /// <summary>
    /// Snapshot of the current members in this channel
    /// </summary>
    public IReadOnlyList<Character> Members => SnapshotMembers();

    public int MemberCount
    {
        get { lock (_membersLock) return _members.Count; }
    }

    /// <summary>
    /// Internal Id
    /// </summary>
    public long InternalId { get; init; }

    /// <summary>
    /// Internal name of this channel
    /// </summary>
    public string InternalName { get; set; } = string.Empty;

    /// <summary>
    /// Whether every player of the faction reads what the members write
    /// </summary>
    public bool IsFactionWide { get; init; }

    /// <summary>
    /// Add a character to a channel
    /// </summary>
    /// <param name="character"></param>
    /// <returns></returns>
    public bool JoinChannel(Character character)
    {
        if (character == null)
            return false;

        lock (_membersLock)
        {
            if (_members.Contains(character))
                return false;
            _members.Add(character);
        }

        character.SendPacket(new SCJoinedChatChannelPacket(ChatType, SubType, Faction));

        return true;
    }

    /// <summary>
    /// Adds a character to a channel and tells the client about it even if the character is already in it.
    /// The zone channel is joined during character selection, before the client can take chat packets.
    /// A client that was never told refuses to send shout, trade and party search messages.
    /// </summary>
    /// <param name="character"></param>
    public void JoinAndAnnounce(Character character)
    {
        if (!JoinChannel(character))
            character?.SendPacket(new SCJoinedChatChannelPacket(ChatType, SubType, Faction));
    }

    /// <summary>
    /// Removes a character from the channel
    /// </summary>
    /// <param name="character"></param>
    /// <returns></returns>
    public bool LeaveChannel(Character character)
    {
        if (character == null)
            return false;

        lock (_membersLock)
        {
            if (!_members.Remove(character))
                return false;
        }

        // The client joins the channel of its own side at login and has to stay in it to read on
        if (!IsOpenTo(character))
            character.SendPacket(new SCLeavedChatChannelPacket(ChatType, SubType, Faction));
        return true;
    }

    /// <summary>
    /// Sends a message to everybody who reads the channel
    /// </summary>
    /// <param name="origin">Can be null or be the character that is the origin of the message</param>
    /// <param name="msg">Text to send</param>
    /// <param name="ability"></param>
    /// <param name="languageType"></param>
    /// <returns>Number of characters the message was sent to</returns>
    public int SendMessage(Character origin, string msg, int ability = 0, byte languageType = 0)
    {
        var readers = IsFactionWide ? Readers(SnapshotMembers(), WorldManager.Instance.GetAllCharacters()) : SnapshotMembers();
        foreach (var reader in readers)
            reader.SendPacket(new SCChatMessagePacket(ChatType, origin ?? reader, msg, ability, languageType));
        return readers.Length;
    }

    /// <summary>
    /// The members and all players of the faction. Bots only read the channels they are in.
    /// </summary>
    internal Character[] Readers(IReadOnlyList<Character> members, IEnumerable<Character> characters)
    {
        return [.. members.Union(characters.Where(character => character.IsOnline && IsOpenTo(character) && !BotManager.IsBot(character)))];
    }

    private bool IsOpenTo(Character character) => IsFactionWide && character.Faction?.MotherId == Faction;

    /// <summary>
    /// Sends a GamePacket to all members of the chat channel
    /// </summary>
    /// <param name="packet">Packet to send</param>
    /// <returns>Number of members the packet was sent to</returns>
    public int SendPacket(GamePacket packet)
    {
        var members = SnapshotMembers();
        foreach (var member in members)
            member.SendPacket(packet);
        return members.Length;
    }

    private Character[] SnapshotMembers()
    {
        // A send may synchronously disconnect a recipient and remove it from this channel.
        lock (_membersLock)
            return [.. _members];
    }
}
