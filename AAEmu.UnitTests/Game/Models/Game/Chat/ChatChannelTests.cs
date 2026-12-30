using AAEmu.Game.Core.Network.Connections;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models;
using AAEmu.Game.Models.Game.Bots;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Chat;
using AAEmu.Game.Models.Game.Faction;
using AAEmu.Game.Models.StaticValues;

namespace AAEmu.UnitTests.Game.Models.Game.Chat;

public class ChatChannelTests
{
    [Test]
    public async Task ConcurrentMembershipChangesKeepEveryAcknowledgedJoinAndLeave()
    {
        var channel = new ChatChannel();
        var characters = new Character[96];
        for (var index = 0; index < characters.Length; index++)
            characters[index] = new Character(null) { Name = $"Member{index}" };

        var joins = 0;
        var leaves = 0;
        for (var iteration = 0; iteration < 16; iteration++)
        {
            Parallel.ForEach(characters, character =>
            {
                if (channel.JoinChannel(character))
                    Interlocked.Increment(ref joins);
            });
            await Assert.That(channel.SendMessage(null, "all members joined")).IsEqualTo(characters.Length);
            var joinedMembers = channel.Members;

            Parallel.ForEach(characters, character =>
            {
                if (channel.LeaveChannel(character))
                    Interlocked.Increment(ref leaves);
            });
            await Assert.That(channel.SendMessage(null, "all members left")).IsEqualTo(0);
            await Assert.That(joinedMembers.Count).IsEqualTo(characters.Length);
        }

        await Assert.That(joins).IsEqualTo(characters.Length * 16);
        await Assert.That(leaves).IsEqualTo(joins);
    }

    /// <summary>
    /// The zone channel is joined during character selection, the client only listens once it is in the world
    /// </summary>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task JoinAndAnnounce_AlwaysTellsTheClient(bool joinedBefore)
    {
        var channel = new ChatChannel { ChatType = ChatType.Shout, SubType = 5 };
        var packets = new List<GamePacket>();
        var character = new Character(null);
        character.Connection = new GameConnection(new BotSession { SkipEncoding = true, PacketObserver = packets.Add });
        if (joinedBefore)
            channel.JoinChannel(character);
        packets.Clear();

        channel.JoinAndAnnounce(character);

        await Assert.That(packets.OfType<SCJoinedChatChannelPacket>().Count()).IsEqualTo(1);
        await Assert.That(channel.MemberCount).IsEqualTo(1);
    }

    [Test]
    public async Task Readers_OfAFactionWideChannel_AreMembersAndPlayersOfThatSide()
    {
        var botAccount = AppConfiguration.Instance.Bots.AccountIdBase;
        var channel = new ChatChannel { ChatType = ChatType.Judge, Faction = FactionsEnum.NuiaAlliance, IsFactionWide = true };
        var pirateInTheDock = Of(FactionsEnum.Pirate, 1);
        var jurorBot = Of(FactionsEnum.NuiaAlliance, 2, botAccount);
        var player = Of(FactionsEnum.NuiaAlliance, 3);
        var otherSide = Of(FactionsEnum.HaranyaAlliance, 4);
        var otherBot = Of(FactionsEnum.NuiaAlliance, 5, botAccount + 1);
        var stillLoading = Of(FactionsEnum.NuiaAlliance, 6, isOnline: false);

        var readers = channel.Readers([pirateInTheDock, jurorBot], [pirateInTheDock, jurorBot, player, otherSide, otherBot, stillLoading]);

        await Assert.That(readers.Select(reader => reader.Id).Order().ToArray()).IsEquivalentTo(new uint[] { 1, 2, 3 });
    }

    /// <summary>
    /// A client that was told it left could no longer read the trials of others
    /// </summary>
    [Test]
    [Arguments(false, FactionsEnum.NuiaAlliance, 1)]
    [Arguments(true, FactionsEnum.NuiaAlliance, 0)]
    [Arguments(true, FactionsEnum.HaranyaAlliance, 1)]
    public async Task LeaveChannel_FactionWide_TellsOnlyThoseWhoReadNoLonger(bool isFactionWide, FactionsEnum faction, int expected)
    {
        var channel = new ChatChannel { ChatType = ChatType.Judge, Faction = FactionsEnum.NuiaAlliance, IsFactionWide = isFactionWide };
        var packets = new List<GamePacket>();
        var character = Of(faction, 1);
        character.Connection = new GameConnection(new BotSession { SkipEncoding = true, PacketObserver = packets.Add });
        channel.JoinChannel(character);

        await Assert.That(channel.LeaveChannel(character)).IsTrue();

        await Assert.That(packets.OfType<SCLeavedChatChannelPacket>().Count()).IsEqualTo(expected);
        await Assert.That(channel.MemberCount).IsEqualTo(0);
    }

    private static Character Of(FactionsEnum faction, uint id, ulong account = 0, bool isOnline = true)
    {
        return new Character(null) { Id = id, AccountId = account, IsOnline = isOnline, Faction = new SystemFaction { Id = faction, MotherId = faction } };
    }
}
