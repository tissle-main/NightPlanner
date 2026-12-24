using NightPlanner.Planning.Forecasting;

namespace NightPlanner.Planning.Tests.Forecasting;

public sealed class FairnessSharesTests
{
    [Test]
    [Arguments(0.5, 0.5, 0)]
    [Arguments(0.2, 0.6, 0)]
    [Arguments(0.25, 0.246, 0)]
    [Arguments(0.25, 0.1, 15)]
    [Arguments(0.5, 0.375, 13)]
    [Arguments(0.4, 0.1, 30)]
    [Arguments(0.9, 0.1, 30)]
    public async Task BonusOf_FollowsFormulaOfSpecification(double target, double actual, int expected)
    {
        //Act
        int bonus = FairnessShares.BonusOf((decimal)target, (decimal)actual);

        //Assert
        await Assert.That(bonus).IsEqualTo(expected);
    }

    [Test]
    public async Task Shares_AreEqual_BeforeAnythingIsPlanned()
    {
        //Arrange
        FairnessShares shares = new(new Dictionary<int, int>
        {
            [1] = 300,
            [2] = 100,
        });

        //Act
        decimal? target = shares.TargetOf(1);
        decimal? actual = shares.ActualOf(1);
        int bonus = shares.BonusOf(1);

        //Assert
        await Assert.That(target).IsEqualTo(0.75m);
        await Assert.That(actual).IsEqualTo(0.75m);
        await Assert.That(bonus).IsEqualTo(0);
        await Assert.That(shares.MaxDeviation).IsEqualTo(0m);
    }

    [Test]
    public async Task Shares_AreZero_WhenNoProgramHasQuota()
    {
        //Arrange
        FairnessShares shares = new(new Dictionary<int, int>
        {
            [1] = 0,
            [2] = 0,
        });

        //Act
        decimal? target = shares.TargetOf(1);
        decimal? actual = shares.ActualOf(1);
        int bonus = shares.BonusOf(1);

        //Assert
        await Assert.That((target, actual, bonus)).IsEqualTo((0m, 0m, 0));
        await Assert.That(shares.MaxDeviation).IsEqualTo(0m);
    }

    [Test]
    public async Task Shares_CountOnlyCompetingPrograms()
    {
        //Arrange
        FairnessShares shares = new(new Dictionary<int, int>
        {
            [1] = 300,
            [2] = 100,
        });

        //Act
        shares.Add(1, 60);
        shares.Add(2, 60);
        shares.Add(3, 600);

        //Assert
        await Assert.That(shares.ActualOf(1)).IsEqualTo(0.5m);
        await Assert.That(shares.BonusOf(1)).IsEqualTo(25);
        await Assert.That(shares.BonusOf(2)).IsEqualTo(0);
        await Assert.That(shares.BonusOf(3)).IsEqualTo(0);
        await Assert.That(shares.TargetOf(3)).IsNull();
        await Assert.That(shares.MaxDeviation).IsEqualTo(0.25m);
    }
}