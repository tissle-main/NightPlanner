using System.Globalization;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Programs;
using NightPlanner.Domain.Series;
using NightPlanner.Domain.Tests.Fakes;
using NightPlanner.Domain.Tests.ObservationBlocks;

namespace NightPlanner.Domain.Tests.Series;

public sealed class CadenceSeriesTests
{
    #region Static
    private static CadenceSeries CreateExample()
    {
        //Example 8 of the specification.
        return EntityId.Assign(new CadenceSeries(programId: 0, instanceCount: 4, periodNights: 3, toleranceNights: 1, March(14)), 1);
    }
    private static IReadOnlyList<ObservationBlock> CreateInstances(CadenceSeries series)
    {
        SeriesTemplate template = new(TargetId: 1, DurationMinutes: 60, ["imaging"], MaxCloudCover: 30m, MaxSeeing: 1.2m);
        return series.CreateInstances(template, ObservationBlockFactory.SubmittedAt);
    }
    private static void Complete(ObservationBlock block, ScienceProgram program)
    {
        block.Schedule(program);
        block.Start(ObservationBlockFactory.NightTime);
        block.Complete(program, ObservationBlockFactory.NightTime.AddHours(1));
    }
    private static DateOnly March(int day)
    {
        return new DateOnly(2026, 3, day);
    }
    private static string Statuses(IEnumerable<ObservationBlock> instances)
    {
        return string.Join(' ', instances.Select(i => i.Status));
    }
    #endregion

    #region Instance
    [Test]
    public async Task CreateInstances_GivesNightsOfSpecificationExample()
    {
        //Arrange
        CadenceSeries series = CreateExample();

        //Act
        IReadOnlyList<ObservationBlock> instances = CreateInstances(series);
        string nights = string.Join(' ', instances.Select(
            i => string.Create(CultureInfo.InvariantCulture, $"{i.SeriesIndex}:{i.FirstNight:dd}-{i.LastNight:dd}")
        ));

        //Assert
        await Assert.That(nights).IsEqualTo("0:13-15 1:16-18 2:19-21 3:22-24");
        await Assert.That(instances.All(i => i.IsTimeCritical && i.SeriesId == series.Id)).IsTrue();
    }

    [Test]
    [Arguments(1, 3, 1, ErrorCodes.SeriesInstancesInvalid)]
    [Arguments(21, 3, 1, ErrorCodes.SeriesInstancesInvalid)]
    [Arguments(4, 0, 0, ErrorCodes.SeriesPeriodInvalid)]
    [Arguments(4, 31, 1, ErrorCodes.SeriesPeriodInvalid)]
    [Arguments(4, 3, -1, ErrorCodes.SeriesToleranceInvalid)]
    [Arguments(4, 4, 2, ErrorCodes.SeriesToleranceInvalid)]
    [Arguments(4, 3, int.MaxValue, ErrorCodes.SeriesToleranceInvalid)]
    public async Task Constructor_Throws_WhenParametersAreOutsideLimits(int instances, int period, int tolerance, string expectedCode)
    {
        //Act
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            _ = new CadenceSeries(1, instances, period, tolerance, March(14));
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(expectedCode);
    }

    [Test]
    [Arguments(2, 1, 0)]
    [Arguments(20, 30, 14)]
    [Arguments(4, 5, 2)]
    public async Task NightsOf_NeverOverlap_AtLimits(int instances, int period, int tolerance)
    {
        //Arrange
        CadenceSeries series = new(1, instances, period, tolerance, March(20));

        //Act
        List<NightRange> nights = Enumerable.Range(0, instances).Select(series.NightsOf).ToList();
        bool separate = nights.Zip(nights.Skip(1)).All(p => p.First.Last < p.Second.First);

        //Assert
        await Assert.That(separate).IsTrue();
    }

    [Test]
    public async Task Constructor_Throws_WhenNightsAreOutsideCalendar()
    {
        //Act
        DomainException late = Assert.Throws<DomainException>(static void() =>
        {
            _ = new CadenceSeries(programId: 1, instanceCount: 4, periodNights: 3, toleranceNights: 1, DateOnly.MaxValue);
        });
        DomainException early = Assert.Throws<DomainException>(static void() =>
        {
            _ = new CadenceSeries(programId: 1, instanceCount: 4, periodNights: 3, toleranceNights: 1, DateOnly.MinValue);
        });

        //Assert
        await Assert.That(late.Code).IsEqualTo(ErrorCodes.SeriesAnchorInvalid);
        await Assert.That(early.Code).IsEqualTo(ErrorCodes.SeriesAnchorInvalid);
    }

    [Test]
    public async Task RequireNotBefore_AcceptsFirstNight_AndThrowsAfterIt()
    {
        //Arrange
        CadenceSeries series = CreateExample();

        //Act
        series.RequireNotBefore(March(13));
        DomainException exception = Assert.Throws<DomainException>(void() =>
        {
            series.RequireNotBefore(March(14));
        });

        //Assert
        await Assert.That(exception.Code).IsEqualTo(ErrorCodes.SeriesAnchorTooEarly);
    }

    [Test]
    public async Task Expire_FailsSeries_AsInSpecificationExample()
    {
        //Arrange
        CadenceSeries series = CreateExample();
        ScienceProgram program = ObservationBlockFactory.CreateProgram();
        IReadOnlyList<ObservationBlock> instances = CreateInstances(series);
        Complete(instances[0], program);

        //Act
        SeriesExpiry lastNight = series.Expire(instances, program, March(18));
        string onLastNight = Statuses(instances);
        SeriesExpiry first = series.Expire(instances, program, March(21));
        string afterFirst = Statuses(instances);
        SeriesStatus stillActive = series.Status;
        SeriesExpiry second = series.Expire(instances, program, March(22));

        //Assert
        await Assert.That((onLastNight, lastNight.Missed.Count)).IsEqualTo(("Completed Pending Pending Pending", 0));
        await Assert.That((afterFirst, first.HasFailed, stillActive)).IsEqualTo(("Completed Missed Pending Pending", false, SeriesStatus.Active));
        await Assert.That(Statuses(instances)).IsEqualTo("Completed Missed Missed Cancelled");
        await Assert.That((second.HasFailed, series.Status)).IsEqualTo((true, SeriesStatus.Failed));
    }

    [Test]
    [Arguments(2, 0)]
    [Arguments(3, 1)]
    [Arguments(5, 1)]
    [Arguments(6, 2)]
    [Arguments(20, 6)]
    public async Task IsFailed_AllowsThirdOfInstances(int instances, int allowed)
    {
        //Act
        bool atLimit = CadenceSeries.IsFailed(instances, allowed);
        bool aboveLimit = CadenceSeries.IsFailed(instances, allowed + 1);

        //Assert
        await Assert.That(atLimit).IsFalse();
        await Assert.That(aboveLimit).IsTrue();
    }

    [Test]
    public async Task Expire_CancelsScheduledInstancesAndReleasesQuota_WhenSeriesFails()
    {
        //Arrange
        CadenceSeries series = CreateExample();
        ScienceProgram program = ObservationBlockFactory.CreateProgram();
        IReadOnlyList<ObservationBlock> instances = CreateInstances(series);
        instances[3].Schedule(program);

        //Act
        SeriesExpiry expiry = series.Expire(instances, program, March(19));
        string whenTwoMissed = Statuses(instances);

        //Assert
        await Assert.That(whenTwoMissed).IsEqualTo("Missed Missed Cancelled Cancelled");
        await Assert.That(expiry.Cancelled.Count).IsEqualTo(2);
        await Assert.That(program.ReservedMinutes).IsEqualTo(0);
    }

    [Test]
    public async Task Expire_MissesScheduledInstanceAndReleasesQuota_WhenItWasNeverStarted()
    {
        //Arrange
        CadenceSeries series = CreateExample();
        ScienceProgram program = ObservationBlockFactory.CreateProgram();
        IReadOnlyList<ObservationBlock> instances = CreateInstances(series);
        instances[0].Schedule(program);

        //Act
        SeriesExpiry expiry = series.Expire(instances, program, March(16));

        //Assert
        await Assert.That(expiry.Missed).IsEquivalentTo([instances[0]]);
        await Assert.That(instances[0].Status).IsEqualTo(ObservationBlockStatus.Missed);
        await Assert.That(program.ReservedMinutes).IsEqualTo(0);
    }

    [Test]
    public async Task Expire_KeepsStartedInstance_WhenItsNightsHavePassed()
    {
        //Arrange: the operator has not recorded the result yet.
        CadenceSeries series = CreateExample();
        ScienceProgram program = ObservationBlockFactory.CreateProgram();
        IReadOnlyList<ObservationBlock> instances = CreateInstances(series);
        instances[0].Schedule(program);
        instances[0].Start(ObservationBlockFactory.NightTime);

        //Act
        SeriesExpiry expiry = series.Expire(instances, program, March(16));

        //Assert
        await Assert.That(expiry.Missed.Count).IsEqualTo(0);
        await Assert.That(instances[0].Status).IsEqualTo(ObservationBlockStatus.InProgress);
    }

    [Test]
    public async Task Expire_CancelsInstanceReturnedAfterFailure()
    {
        //Arrange
        CadenceSeries series = CreateExample();
        ScienceProgram program = ObservationBlockFactory.CreateProgram();
        IReadOnlyList<ObservationBlock> instances = CreateInstances(series);
        instances[2].Schedule(program);
        instances[2].Start(ObservationBlockFactory.NightTime);
        series.Expire(instances, program, March(19));
        instances[2].Fail(program);

        //Act
        SeriesExpiry expiry = series.Expire(instances, program, March(19));

        //Assert
        await Assert.That(instances[2].Status).IsEqualTo(ObservationBlockStatus.Cancelled);
        await Assert.That(expiry.HasFailed).IsFalse();
    }

    [Test]
    public async Task Miss_Throws_WhenBlockIsNotDue()
    {
        //Arrange
        ObservationBlock instance = CreateInstances(CreateExample())[0];
        ObservationBlock ordinary = ObservationBlockFactory.Create();

        //Act
        DomainException open = Assert.Throws<DomainException>(void() =>
        {
            instance.Miss(program: null, March(15));
        });
        DomainException notInSeries = Assert.Throws<DomainException>(void() =>
        {
            ordinary.Miss(program: null, March(15));
        });

        //Assert
        await Assert.That(open.Code).IsEqualTo(ErrorCodes.ObIntervalNotPassed);
        await Assert.That(notInSeries.Code).IsEqualTo(ErrorCodes.ObNotInSeries);
    }
    #endregion
}