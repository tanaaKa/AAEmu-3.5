using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.Id;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Network.Connections;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Core.Packets.C2G;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.Bots;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Containers;
using AAEmu.Game.Models.Game.Items.Templates;
using AAEmu.Game.Models.Game.Mails;
using AAEmu.UnitTests.Utils;
using AAEmu.UnitTests.Utils.Mocks;
using System.Runtime.CompilerServices;

namespace AAEmu.UnitTests.Game.Models.Game.Char;

/// <summary>
/// Takes attachments out of mails the way the client asks for it
/// </summary>
[NotInParallel]
public sealed class CharacterMailsTests
{
    private const uint PlayerId = 1;
    private const string PlayerName = "Anarchy";

    private readonly SingletonScope _scope = new();
    private readonly List<GamePacket> _packets = [];
    private readonly ItemTemplate _shard = new() { Id = 16350, MaxCount = 100 };
    private CharacterMock _player;
    private ItemContainer _bag;
    private MailManager _mailManager;
    private ulong _nextItemId = 500;

    [Before(Test)]
    public void Setup()
    {
        _player = new CharacterMock { Id = PlayerId, Name = PlayerName, AccountId = 1 };
        _player.Connection = new GameConnection(new BotSession { SkipEncoding = true, PacketObserver = _packets.Add }) { ActiveChar = _player };
        _player.Mails = new CharacterMails(_player);
        _bag = new ItemContainer(0, SlotType.Inventory, false, null) { ContainerSize = 5 };
        _player.Inventory = (Inventory)RuntimeHelpers.GetUninitializedObject(typeof(Inventory));
        SingletonScope.SetField(_player.Inventory, "<Bag>k__BackingField", _bag);

        var names = _scope.Install(new NameManager());
        names.Load([], [], []);
        names.AddCharacter(PlayerId, PlayerName, 1);
        var mailIds = new MailIdManager();
        mailIds.Initialize();
        var world = Mock.Of<IWorldManager>();
        world.GetCharacterById(PlayerId).Returns(_player);
        world.GetCharacter(PlayerName).Returns(_player);
        _mailManager = _scope.Install(new MailManager(mailIds, names, Mock.Of<IItemManager>().Object, Mock.Of<ITaskManager>().Object,
            world.Object, new Lazy<IHousingManager>(() => Mock.Of<IHousingManager>().Object), Mock.Of<ILocalizationManager>().Object));
        _scope.Install(new ItemManager(null, Mock.Of<IItemIdManager>().Object, null, null, null, null));
    }

    [After(Test)]
    public void Cleanup() => _scope.Dispose();

    [Test]
    public async Task ReceiveAll_AuctionPurchase_GivesTheItemAndEndsTheWait()
    {
        var mail = SendMail(MailType.AucBidWin, 0, 63);
        _player.Mails.ReadMail(false, mail.Id);
        _packets.Clear();

        ClickReceiveAll(mail.Id);

        await Assert.That(_bag.Items.Sum(item => item.Count)).IsEqualTo(63);
        await Assert.That(mail.Body.Attachments).IsEmpty();
        await Assert.That(mail.Header.Attachments).IsEqualTo((byte)0);
        await Assert.That(TakenAnswers()).IsEquivalentTo(["money=False last=True items=1"]);
    }

    [Test]
    public async Task ReceiveAll_SeveralItems_OnlyTheLastAnswerEndsTheWait()
    {
        _shard.MaxCount = 1;
        var mail = SendMail(MailType.BattlefieldReward, 0, 1, 1, 1);

        ClickReceiveAll(mail.Id);

        await Assert.That(_bag.Items.Count).IsEqualTo(3);
        await Assert.That(string.Join("|", TakenAnswers()))
            .IsEqualTo("money=False last=False items=1|money=False last=False items=1|money=False last=True items=1");
        await Assert.That(_player.Mails.UnreadMailCount.UnreadReceived).IsEqualTo(0);
        await Assert.That(_player.Mails.UnreadMailCount.TotalReceived).IsEqualTo(1);
    }

    [Test]
    public async Task ReceiveAll_BagFull_KeepsTheItemAndEndsTheWait()
    {
        _bag.ContainerSize = 0;
        var mail = SendMail(MailType.AucBidWin, 0, 63);

        ClickReceiveAll(mail.Id);

        await Assert.That(mail.Body.Attachments.Count).IsEqualTo(1);
        await Assert.That(mail.Header.Attachments).IsEqualTo((byte)1);
        await Assert.That(TakenAnswers()).IsEquivalentTo(["money=False last=True items=0"]);
    }

    [Test]
    public async Task ReceiveAll_SpaceOnlyInSeveralStacks_KeepsTheItemAndEndsTheWait()
    {
        _bag.ContainerSize = 2;
        _bag.AddOrMoveExistingItem(AAEmu.Game.Models.Game.Items.Actions.ItemTaskType.Invalid, MakeItem(60), 0);
        _bag.AddOrMoveExistingItem(AAEmu.Game.Models.Game.Items.Actions.ItemTaskType.Invalid, MakeItem(60), 1);
        var mail = SendMail(MailType.AucBidWin, 0, 63);

        ClickReceiveAll(mail.Id);

        await Assert.That(_bag.Items.Sum(item => item.Count)).IsEqualTo(120);
        await Assert.That(mail.Body.Attachments.Count).IsEqualTo(1);
        await Assert.That(TakenAnswers()).IsEquivalentTo(["money=False last=True items=0"]);
    }

    [Test]
    public async Task ReceiveAll_MailWithoutAttachments_EndsTheWait()
    {
        var mail = SendMail(MailType.SysExpress, 0);

        ClickReceiveAll(mail.Id);

        await Assert.That(TakenAnswers()).IsEquivalentTo(["money=False last=True items=0"]);
    }

    [Test]
    public async Task ReceiveAll_UnknownMail_EndsTheWait()
    {
        ClickReceiveAll(4711);

        await Assert.That(TakenAnswers()).IsEquivalentTo(["money=False last=True items=0"]);
    }

    [Test]
    public async Task ReceiveAll_MailOfSomebodyElse_TakesNothing()
    {
        var mail = SendMail(MailType.AucBidWin, 0, 63);
        mail.Header.ReceiverId = PlayerId + 1;

        ClickReceiveAll(mail.Id);

        await Assert.That(_bag.Items).IsEmpty();
        await Assert.That(mail.Body.Attachments.Count).IsEqualTo(1);
    }

    [Test]
    public async Task ReadMail_StaysInTheTotalUntilItIsDeleted()
    {
        var mail = SendMail(MailType.SysExpress, 0);
        SendMail(MailType.SysExpress, 0);
        var count = _player.Mails.UnreadMailCount;

        _player.Mails.ReadMail(false, mail.Id);
        await Assert.That((count.TotalReceived, count.UnreadReceived)).IsEqualTo((2, 1));

        _player.Mails.OpenMailbox();
        await Assert.That((count.TotalReceived, count.UnreadReceived)).IsEqualTo((2, 1));

        _player.Mails.DeleteMail(mail.Id, false);
        await Assert.That((count.TotalReceived, count.UnreadReceived)).IsEqualTo((1, 1));
    }

    [Test]
    public async Task Login_LettersReadBefore_AreInTheTotalSentToTheClient()
    {
        var read = SendMail(MailType.AucBidWin, 0, 63);
        _player.Mails.ReadMail(false, read.Id);
        SendMail(MailType.SysExpress, 0);
        var offline = SendMail(MailType.SysExpress, 0);
        offline.IsDelivered = false;
        _packets.Clear();

        _player.Mails = new CharacterMails(_player);
        _player.Mails.CountReceived(_mailManager.AllPlayerMails.Values);
        _player.Mails.SendUnreadMailCount();

        var sent = _packets.OfType<SCCountUnreadMailPacket>().Single().Write(new PacketStream());
        sent.ReadInt32();
        await Assert.That(sent.ReadInt32()).IsEqualTo(2);
        await Assert.That(_player.Mails.UnreadMailCount.UnreadReceived).IsEqualTo(1);

        _mailManager.CheckAllMailTimings();
        await Assert.That(_player.Mails.UnreadMailCount.TotalReceived).IsEqualTo(3);
        await Assert.That(_player.Mails.UnreadMailCount.UnreadReceived).IsEqualTo(2);
    }

    [Test]
    public async Task Login_SentLetters_AreNotInTheReceivedTotal()
    {
        var mail = SendMail(MailType.SysExpress, 0);
        mail.Header.SenderId = PlayerId;
        mail.Header.ReceiverId = PlayerId + 1;

        _player.Mails.CountReceived([mail]);

        await Assert.That(_player.Mails.UnreadMailCount.TotalReceived).IsEqualTo(0);
    }

    [Test]
    [Arguments(MailType.Promotion, MailStatus.Unread)]
    [Arguments(MailType.Promotion, MailStatus.Read)]
    [Arguments(MailType.Charged, MailStatus.Unread)]
    [Arguments(MailType.Charged, MailStatus.Read)]
    public async Task OpenMailbox_MarketplaceMail_SendsTheTextBeforeTheEndOfTheList(MailType type, MailStatus status)
    {
        var mail = SendMail(type, 0, 1);
        mail.Header.Status = status;
        SendMail(MailType.SysExpress, 0);
        _packets.Clear();

        _player.Mails.OpenMailbox(MailBoxListKind.Commercial);

        var body = _packets.OfType<SCMailBodyPacket>().Single();
        var sent = body.Write(new PacketStream());
        await Assert.That(sent.ReadBoolean()).IsTrue();
        await Assert.That(sent.ReadBoolean()).IsFalse();
        await Assert.That(sent.ReadInt64()).IsEqualTo(mail.Id);
        await Assert.That(_packets.IndexOf(body)).IsLessThan(_packets.FindIndex(packet => packet is SCMailListEndPacket));
    }

    [Test]
    public async Task OpenMailbox_LetterGoneUnnoticed_TellsTheClientTheRightTotalOnce()
    {
        var gone = SendMail(MailType.SysExpress, 0);
        var kept = SendMail(MailType.SysExpress, 0);
        kept.Header.Status = MailStatus.Read;
        _mailManager.DeleteMail(gone.Id);
        _packets.Clear();

        _player.Mails.OpenMailbox();
        _player.Mails.OpenMailbox();

        var sent = _packets.OfType<SCCountUnreadMailPacket>().Single().Write(new PacketStream());
        sent.ReadInt32();
        await Assert.That(sent.ReadInt32()).IsEqualTo(1);
        await Assert.That(_packets.OfType<SCMailListPacket>().Count()).IsEqualTo(2);
    }

    /// <summary>
    /// A player bought three times in the auction house and had taken the first item, the mailbox showed 2 of 3 letters and kept loading
    /// </summary>
    [Test]
    public async Task ListMail_InboxWithAReadLetter_ListsEveryLetterForTheInbox()
    {
        var read = SendMail(MailType.AucBidWin, 0, 1);
        var second = SendMail(MailType.AucBidWin, 0, 1);
        var third = SendMail(MailType.AucBidWin, 0, 1);
        SendMail(MailType.Promotion, 0, 1);
        ClickReceiveAll(read.Id);
        _packets.Clear();

        RequestList(1, 3, 1);

        var listed = _packets.OfType<SCMailListPacket>().Select(ReadListed).ToList();
        await Assert.That(listed.Select(mail => mail.Id)).IsEquivalentTo([read.Id, second.Id, third.Id]);
        await Assert.That(listed.All(mail => mail is { IsSent: false, Total: 3, Kind: 1, Left: 0 })).IsTrue();
        await Assert.That(listed.Single(mail => mail.Id == read.Id).Status).IsEqualTo((byte)MailStatus.Read);

        var end = _packets.OfType<SCMailListEndPacket>().Single().Write(new PacketStream());
        await Assert.That(end.Count).IsEqualTo(33);
        await Assert.That(end.ReadByte()).IsEqualTo((byte)1);
        end.ReadInt32();
        await Assert.That(end.ReadInt32()).IsEqualTo(3);
    }

    [Test]
    [Arguments((byte)2, MailType.SysExpress, true)]
    [Arguments((byte)3, MailType.Promotion, false)]
    [Arguments((byte)4, MailType.MiaRecv, false)]
    public async Task ListMail_OtherLists_HoldOnlyTheirOwnLetters(byte kind, MailType type, bool isSent)
    {
        SendMail(MailType.SysExpress, 0);
        var wanted = SendMail(type, 0);
        if (isSent)
        {
            wanted.Header.SenderId = PlayerId;
            wanted.Header.ReceiverId = PlayerId + 1;
        }
        _packets.Clear();

        RequestList(kind, 1, 10);

        var listed = ReadListed(_packets.OfType<SCMailListPacket>().Single());
        await Assert.That((listed.Id, listed.IsSent, listed.Total, listed.Kind)).IsEqualTo((wanted.Id, isSent, 1, kind));
        await Assert.That(_packets.OfType<SCMailListEndPacket>().Single().Write(new PacketStream()).ReadByte()).IsEqualTo(kind);
    }

    [Test]
    [Arguments((byte)0)]
    [Arguments((byte)77)]
    public async Task ListMail_UnknownList_SendsAllOfThem(byte kind)
    {
        SendMail(MailType.SysExpress, 0);
        SendMail(MailType.Promotion, 0);
        _packets.Clear();

        RequestList(kind, 1, 10);

        await Assert.That(string.Join(",", _packets.OfType<SCMailListPacket>().Select(packet => ReadListed(packet).Kind))).IsEqualTo("1,3");
        await Assert.That(_packets.OfType<SCMailListEndPacket>().Count()).IsEqualTo(4);
    }

    [Test]
    public async Task DeletedMail_ItsNumberIsNotGivenToTheNextOne()
    {
        var gone = SendMail(MailType.SysExpress, 0);
        _mailManager.DeleteMail(gone.Id);

        await Assert.That(SendMail(MailType.SysExpress, 0).Id).IsNotEqualTo(gone.Id);
    }

    private BaseMail SendMail(MailType type, int money, params int[] itemCounts)
    {
        var mail = new BaseMail
        {
            MailType = type,
            Title = "title",
            ReceiverName = PlayerName,
            Header = { ReceiverId = PlayerId, SenderName = ".test", Status = MailStatus.Unread },
            Body = { Text = "body", CopperCoins = money, RecvDate = DateTime.UtcNow.AddMinutes(-1) }
        };
        foreach (var count in itemCounts)
            mail.Body.Attachments.Add(MakeItem(count));
        if (!mail.Send())
            throw new InvalidOperationException("test mail was not sent");
        return mail;
    }

    private void RequestList(byte kind, int start, int count)
    {
        var packet = new CSListMailPacket { Connection = _player.Connection };
        packet.Read(new PacketStream().Write(kind).Write(start).Write(count).Write(false).Write(false));
    }

    private static (bool IsSent, int Total, long Id, byte Status, byte Kind, int Left) ReadListed(SCMailListPacket packet)
    {
        var data = packet.Write(new PacketStream());
        var isSent = data.ReadBoolean();
        var total = data.ReadInt32();
        var id = data.ReadInt64();
        data.ReadByte();
        var status = data.ReadByte();
        data.ReadString();
        data.ReadString();
        data.ReadByte();
        data.ReadString();
        data.ReadDateTime();
        data.ReadBoolean();
        data.ReadInt64();
        return (isSent, total, id, status, data.ReadByte(), data.LeftBytes);
    }

    private Item MakeItem(int count) => new(0, _nextItemId++, _shard, count);

    /// <summary>
    /// The packet behind both "receive" buttons, looked up like one from a real client
    /// </summary>
    private void ClickReceiveAll(long mailId)
    {
        var packet = new CSTakeAttachmentSequentially { Connection = _player.Connection };
        packet.Read(new PacketStream().Write(mailId));
    }

    private List<string> TakenAnswers()
    {
        var answers = new List<string>();
        foreach (var packet in _packets.OfType<SCAttachmentTakenPacket>())
        {
            var data = packet.Write(new PacketStream());
            data.ReadInt64();
            var money = data.ReadBoolean();
            data.ReadBoolean();
            answers.Add($"money={money} last={data.ReadBoolean()} items={data.ReadByte()}");
        }
        return answers;
    }
}
