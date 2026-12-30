using System.Numerics;

using AAEmu.Game.Models.Game.AI;
using AAEmu.Game.Models.Game.NPChar;

namespace AAEmu.UnitTests.Game.Models;

public class NpcHelpRulesTests
{
    private static NpcTemplate Template(bool accept = true, bool ignoreNpcAttacker = false) => new()
    {
        AcceptAggroLink = accept,
        AggroLinkSpecialIgnoreNpcAttacker = ignoreNpcAttacker
    };

    [Test]
    public async Task CanAnswer_NormalLink_IsTrue()
    {
        await Assert.That(NpcHelpRules.CanAnswer(Template(), false, false)).IsTrue();
        await Assert.That(NpcHelpRules.CanAnswer(Template(), true, false)).IsTrue();
    }

    [Test]
    public async Task CanAnswer_IgnoresNpcAttacker_IsFalseForNpcOnly()
    {
        await Assert.That(NpcHelpRules.CanAnswer(Template(ignoreNpcAttacker: true), true, false)).IsFalse();
        await Assert.That(NpcHelpRules.CanAnswer(Template(ignoreNpcAttacker: true), false, false)).IsTrue();
    }

    [Test]
    public async Task CanAnswer_NoLinkOrFriendlyToAttacker_IsFalse()
    {
        await Assert.That(NpcHelpRules.CanAnswer(Template(accept: false), false, false)).IsFalse();
        await Assert.That(NpcHelpRules.CanAnswer(Template(), false, true)).IsFalse();
        await Assert.That(NpcHelpRules.CanAnswer(null, false, false)).IsFalse();
    }

    [Test]
    [Arguments(5f, false, false, true)]
    [Arguments(7f, false, false, false)]
    [Arguments(5f, true, false, false)]
    [Arguments(5f, true, true, true)]
    [Arguments(7f, true, true, false)]
    public async Task Reaches_MeasuresFromTheFightPlaceAndStopsAtHelpers(float distance, bool cameToHelp, bool sameGroup, bool expected)
    {
        var place = new Vector3(100f, 100f, 10f);

        await Assert.That(NpcHelpRules.Reaches(place with { X = 100f + distance }, place, 6f, cameToHelp, sameGroup)).IsEqualTo(expected);
    }
}
