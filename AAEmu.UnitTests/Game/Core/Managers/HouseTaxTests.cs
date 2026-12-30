using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Models;
using AAEmu.Game.Models.Game.Housing;
using AAEmu.Game.Models.Game.Mails;
using AAEmu.UnitTests.Utils;

namespace AAEmu.UnitTests.Game.Core.Managers;

[NotInParallel]
public class HouseTaxTests
{
    private const uint HouseId = 12;

    private readonly SingletonScope _managers = new();
    private readonly Mock<IMailManager> _mails = Mock.Of<IMailManager>();
    private HousingManager _housing;

    [Before(Test)]
    public void Setup()
    {
        _managers.Install(new NameManager());
        _mails.GetMyHouseMails(HouseId).Returns([new BaseMail()]);
        _housing = new HousingManager(null, null, null, null, null, Mock.Of<ISkillManager>().Object, null, null, null, _mails.Object, null, null, null, null);
    }

    [After(Test)]
    public void Teardown() => _managers.Dispose();

    [Test]
    public async Task UnfinishedHouse_OwesNothingAndLosesAnOldBill()
    {
        var house = CreateHouse(1);
        // A house from before has a bill and less than a week left
        house.ProtectionEndDate = DateTime.UtcNow.AddDays(3);

        _housing.UpdateTaxInfo(house);

        await Assert.That(house.IsTaxDue).IsFalse();
        _mails.DeleteHouseMails(HouseId).WasCalled(Times.Once);
        _mails.GetMyHouseMails(HouseId).WasNeverCalled();
    }

    [Test]
    public async Task FinishedHouse_GetsItsBillAtOnce()
    {
        var house = CreateHouse(3);

        _housing.UpdateTaxInfo(house);

        await Assert.That(house.IsTaxDue).IsTrue();
        await Assert.That(DaysLeft(house)).IsEqualTo((double)AppConfiguration.Instance.World.DaysForTaxPayment).Within(0.01);
        _mails.GetMyHouseMails(HouseId).WasCalled(Times.Once);
        _mails.DeleteHouseMails(HouseId).WasNeverCalled();
    }

    [Test]
    public async Task PaidTax_IsNotDueAgainBeforeAWeek()
    {
        var house = CreateHouse(3);

        _housing.PayWeeklyTax(house);

        await Assert.That(house.IsTaxDue).IsFalse();
        await Assert.That(DaysLeft(house)).IsEqualTo(14d).Within(0.01);
    }

    [Test]
    [Arguments(1)]
    [Arguments(2)]
    public async Task EachPack_GivesTimeForTheNextOne(int packs)
    {
        var house = CreateHouse(packs);

        await Assert.That(DaysLeft(house)).IsEqualTo((double)House.DaysForBuilding).Within(0.01);
    }

    [Test]
    public async Task AbandonedBuilding_LosesItsPlace()
    {
        var house = CreateHouse(1);
        house.ProtectionEndDate = DateTime.UtcNow.AddSeconds(-1);

        _housing.UpdateTaxInfo(house);

        await Assert.That(house.IsTaxDue).IsFalse();
        _mails.DeleteHouseMails(HouseId).WasCalled(Times.Once);
    }

    private static double DaysLeft(House house) => (house.ProtectionEndDate - DateTime.UtcNow).TotalDays;

    private static House CreateHouse(int packs)
    {
        var template = new HousingTemplate { Id = 181, MainModelId = 1125, HousingBindingDoodad = [] };
        for (var step = 0; step < 3; step++)
            template.BuildSteps.Add(step, new HousingBuildStep { Step = (short)step, ModelId = 1083u + (uint)step, NumActions = 1 });
        var house = new House { Id = HouseId, TemplateId = 181, Template = template, CurrentStep = 0 };
        for (var i = 0; i < packs; i++)
            house.AddBuildAction();
        house.OwnerId = 37;
        return house;
    }
}
