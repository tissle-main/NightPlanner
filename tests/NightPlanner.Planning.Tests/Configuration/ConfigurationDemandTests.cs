using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Targets;
using NightPlanner.Planning.Configuration;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.Tests.Fakes;

namespace NightPlanner.Planning.Tests.Configuration;

public sealed class ConfigurationDemandTests
{
    #region Static
    private static long DemandFor(int instrumentId, PlanningSnapshot snapshot)
    {
        return ConfigurationDemand.Of(snapshot, CancellationToken.None).Single(p => p.InstrumentId == instrumentId).ScoreMinutes;
    }
    #endregion

    #region Instance
    [Test]
    public async Task Of_SumsValueOfCoveredPendingBlocks()
    {
        //Arrange: category B without waiting is worth 60 for an hour.
        PlanningBlock scheduled = Nights.Block(3) with
        {
            Status = ObservationBlockStatus.Scheduled,
        };
        PlanningBlock opportunity = Nights.Block(4) with
        {
            ProgramId = null,
        };
        PlanningBlock spectrum = Nights.Block(5, duration: 30, capability: "spectroscopy");
        PlanningSnapshot snapshot = Nights.Snapshot(Nights.Block(1), Nights.Block(2, duration: 90), scheduled, opportunity, spectrum);

        //Act
        IReadOnlyList<ConfigurationPair> demand = ConfigurationDemand.Of(snapshot, CancellationToken.None);

        //Assert
        await Assert.That(demand.Single(p => p.InstrumentId == Nights.Imager).Value).IsEqualTo(60m + 90m);
        await Assert.That(demand.Single(p => p.InstrumentId == Nights.Spectrograph).Value).IsEqualTo(30m);
    }

    [Test]
    public async Task Of_CountsBlock_ForEveryInstrumentThatCoversIt()
    {
        //Arrange
        PlanningBlock any = Nights.Block(1) with
        {
            RequiredCapabilities = [],
        };

        //Act
        IReadOnlyList<ConfigurationPair> demand = ConfigurationDemand.Of(Nights.Snapshot(any), CancellationToken.None);

        //Assert
        await Assert.That(demand.All(p => p.Value == 60m)).IsTrue();
        await Assert.That(demand.Count).IsEqualTo(2);
    }

    [Test]
    [Arguments(60, 3600L)]
    [Arguments(61, 0L)]
    public async Task Of_NeedsVisibilityForWholeDurationWithoutBreak(int duration, long expected)
    {
        //Arrange: two hours in total, but not more than one at a time.
        PlanningSnapshot snapshot = Nights.Snapshot(Nights.Block(1, duration)) with
        {
            VisibilityWindows =
            [
                new VisibilityWindow(Nights.Target, nightId: 1, Nights.At(0), Nights.At(60)),
                new VisibilityWindow(Nights.Target, nightId: 1, Nights.At(120), Nights.At(180)),
            ],
        };

        //Act
        long demand = DemandFor(Nights.Imager, snapshot);

        //Assert
        await Assert.That(demand).IsEqualTo(expected);
    }

    [Test]
    public async Task Of_IgnoresWeather()
    {
        //Arrange
        PlanningSnapshot snapshot = Nights.Snapshot(Nights.Block(1)) with
        {
            Weather = [],
        };

        //Act
        long demand = DemandFor(Nights.Imager, snapshot);

        //Assert
        await Assert.That(demand).IsEqualTo(3600L);
    }
    #endregion
}