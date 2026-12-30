using AAEmu.Game.Models.Game.Bots;
using AAEmu.Game.Models.Game.Items;

namespace AAEmu.UnitTests.Game.Models.Game.Bots;

public class BotMusicRulesTests
{
    [Test]
    [Arguments("", BotTune.Any, false)]
    [Arguments("some music please", BotTune.Any, false)]
    [Arguments("health", BotTune.Health, false)]
    [Arguments("your lute for us!", BotTune.Health, false)]
    [Arguments("Mana", BotTune.Mana, false)]
    [Arguments("the flute", BotTune.Mana, false)]
    [Arguments("stop", BotTune.Any, true)]
    public async Task TryRead_Order_TellsTheTune(string argument, BotTune expected, bool isEnd)
    {
        var isOrder = BotMusicRules.TryRead(argument, out var tune, out var end);

        await Assert.That(isOrder).IsTrue();
        await Assert.That(tune).IsEqualTo(expected);
        await Assert.That(end).IsEqualTo(isEnd);
    }

    [Test]
    [Arguments("play", BotChatCommand.Play)]
    [Arguments("Play mana!", BotChatCommand.Play)]
    [Arguments("perform health", BotChatCommand.Play)]
    [Arguments("play with us later", BotChatCommand.None)]
    [Arguments("we play mana", BotChatCommand.None)]
    public async Task Parse_LineInPartyChat_TellsAnOrderFromSmallTalk(string line, BotChatCommand expected)
    {
        await Assert.That(BotChatCommands.Parse(line)).IsEqualTo(expected);
    }

    [Test]
    public async Task Choose_NoWish_PlaysWhatIsNeededAndSharesOut()
    {
        await Assert.That(BotMusicRules.Choose(BotTune.Any, 50, 20, 0)).IsEqualTo(BotTune.Health);
        await Assert.That(BotMusicRules.Choose(BotTune.Any, 50, 20, 1)).IsEqualTo(BotTune.Mana);
        await Assert.That(BotMusicRules.Choose(BotTune.Any, 20, 50, 0)).IsEqualTo(BotTune.Mana);
        await Assert.That(BotMusicRules.Choose(BotTune.Any, 0, 50, 1)).IsEqualTo(BotTune.Mana);
        await Assert.That(BotMusicRules.Choose(BotTune.Mana, 50, 0, 0)).IsEqualTo(BotTune.Mana);
    }

    [Test]
    public async Task IsEnough_FullPartyOrTimeOver_EndsTheMusic()
    {
        var now = new DateTime(2026, 12, 29, 12, 0, 0, DateTimeKind.Utc);
        await Assert.That(BotMusicRules.IsEnough(0, 0, now, now.AddMinutes(1))).IsFalse();
        await Assert.That(BotMusicRules.IsEnough(1, 0, now, now.AddMinutes(1))).IsTrue();
        await Assert.That(BotMusicRules.IsEnough(1, 30, now, now.AddMinutes(1))).IsFalse();
        await Assert.That(BotMusicRules.IsEnough(3, 30, now, now)).IsTrue();
        await Assert.That(BotMusicRules.Missing(99)).IsEqualTo(0);
        await Assert.That(BotMusicRules.Missing(40)).IsEqualTo(60);
        await Assert.That(BotMusicRules.InstrumentOf(BotTune.Mana)).IsEqualTo(ItemCategory.Flute);
        await Assert.That(BotMusicRules.InstrumentOf(BotTune.Health)).IsEqualTo(ItemCategory.Lute);
    }

    [Test]
    public async Task Read_PlayForEveryone_GivesEachBotItsNumber()
    {
        BotPartyMember[] party = [new("Anna", false, BotRole.Damage), new("Alia", true, BotRole.Healer), new("Bren", true, BotRole.Tank)];

        var call = BotPartyCallRules.Read("all play mana", party);

        await Assert.That(call.Order).IsEqualTo("play mana");
        await Assert.That(call.IsAddressed).IsTrue();
        await Assert.That(call.NumberOf("alia")).IsEqualTo(0);
        await Assert.That(call.NumberOf("Bren")).IsEqualTo(1);
    }
}
