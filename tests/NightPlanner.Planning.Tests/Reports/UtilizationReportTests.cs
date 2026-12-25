using NightPlanner.Planning.Reports;

namespace NightPlanner.Planning.Tests.Reports;

public sealed class UtilizationReportTests
{
    #region Static
    private static readonly DateOnly Sunday = new(2026, 3, 15);

    private static readonly TelescopeNight[] Nights =
    [
        new(SiteId: 2, TelescopeId: 3, Sunday, NightMinutes: 500, ClosedMinutes: 500, CompletedMinutes: 0, ScheduledMinutes: 0, ArchivedMinutes: 0),
        new(SiteId: 1, TelescopeId: 2, Sunday, NightMinutes: 600, ClosedMinutes: 100, CompletedMinutes: 200, ScheduledMinutes: 0, ArchivedMinutes: 0),
        new(SiteId: 1, TelescopeId: 1, Sunday, NightMinutes: 600, ClosedMinutes: 100, CompletedMinutes: 50, ScheduledMinutes: 0, ArchivedMinutes: 0),
        new(
            SiteId: 1,
            TelescopeId: 1,
            Date: Sunday.AddDays(1),
            NightMinutes: 540,
            ClosedMinutes: 40,
            CompletedMinutes: 0,
            ScheduledMinutes: 300,
            ArchivedMinutes: 0
        ),
    ];
    #endregion

    #region Instance
    [Test]
    public async Task Build_GroupsByTelescope(CancellationToken cancellationToken)
    {
        //Act
        IReadOnlyList<UtilizationRow> rows = UtilizationReport.Build(Nights, UtilizationGrouping.Telescope);

        //Assert
        await Assert.That(rows).IsEquivalentTo(
            expected:
            [
                new UtilizationRow(
                    SiteId: 1,
                    TelescopeId: 1,
                    WeekStart: null,
                    NightMinutes: 1140,
                    ClosedMinutes: 140,
                    CompletedMinutes: 50,
                    ScheduledMinutes: 300,
                    ArchivedMinutes: 0
                ),
                new UtilizationRow(
                    SiteId: 1,
                    TelescopeId: 2,
                    WeekStart: null,
                    NightMinutes: 600,
                    ClosedMinutes: 100,
                    CompletedMinutes: 200,
                    ScheduledMinutes: 0,
                    ArchivedMinutes: 0
                ),
                new UtilizationRow(
                    SiteId: 2,
                    TelescopeId: 3,
                    WeekStart: null,
                    NightMinutes: 500,
                    ClosedMinutes: 500,
                    CompletedMinutes: 0,
                    ScheduledMinutes: 0,
                    ArchivedMinutes: 0
                ),
            ],
            ordering: TUnit.Assertions.Enums.CollectionOrdering.Matching
        );
        await Assert.That(rows[0].Utilization).IsEqualTo(0.35m);
    }

    [Test]
    public async Task Build_GroupsBySite_AddingNightsOfItsTelescopes(CancellationToken cancellationToken)
    {
        //Act
        IReadOnlyList<UtilizationRow> rows = UtilizationReport.Build(Nights, UtilizationGrouping.Site);

        //Assert
        await Assert.That(rows).IsEquivalentTo(
            expected:
            [
                new UtilizationRow(
                    SiteId: 1,
                    TelescopeId: null,
                    WeekStart: null,
                    NightMinutes: 1740,
                    ClosedMinutes: 240,
                    CompletedMinutes: 250,
                    ScheduledMinutes: 300,
                    ArchivedMinutes: 0
                ),
                new UtilizationRow(
                    SiteId: 2,
                    TelescopeId: null,
                    WeekStart: null,
                    NightMinutes: 500,
                    ClosedMinutes: 500,
                    CompletedMinutes: 0,
                    ScheduledMinutes: 0,
                    ArchivedMinutes: 0
                ),
            ],
            ordering: TUnit.Assertions.Enums.CollectionOrdering.Matching
        );
    }

    [Test]
    public async Task Build_StartsWeekOnMonday(CancellationToken cancellationToken)
    {
        //Act
        IReadOnlyList<UtilizationRow> rows = UtilizationReport.Build(Nights, UtilizationGrouping.Week);

        //Assert
        await Assert.That(rows).IsEquivalentTo(
            expected:
            [
                new UtilizationRow(
                    SiteId: null,
                    TelescopeId: null,
                    WeekStart: new DateOnly(2026, 3, 9),
                    NightMinutes: 1700,
                    ClosedMinutes: 700,
                    CompletedMinutes: 250,
                    ScheduledMinutes: 0,
                    ArchivedMinutes: 0
                ),
                new UtilizationRow(
                    SiteId: null,
                    TelescopeId: null,
                    WeekStart: new DateOnly(2026, 3, 16),
                    NightMinutes: 540,
                    ClosedMinutes: 40,
                    CompletedMinutes: 0,
                    ScheduledMinutes: 300,
                    ArchivedMinutes: 0
                ),
            ],
            ordering: TUnit.Assertions.Enums.CollectionOrdering.Matching
        );
    }

    [Test]
    public async Task Build_AddsArchivedMinutes_ToUtilization(CancellationToken cancellationToken)
    {
        //Arrange
        TelescopeNight[] nights = [Nights[2] with { ArchivedMinutes = 100 }, Nights[3] with { ArchivedMinutes = 50 }];

        //Act
        UtilizationRow row = UtilizationReport.Build(nights, UtilizationGrouping.Telescope).Single();

        //Assert
        await Assert.That(row.ArchivedMinutes).IsEqualTo(150);
        await Assert.That(row.Utilization).IsEqualTo(0.5m);
    }

    [Test]
    public async Task Utilization_IsNull_WhenSiteIsAlwaysClosed(CancellationToken cancellationToken)
    {
        //Act
        IReadOnlyList<UtilizationRow> rows = UtilizationReport.Build(Nights.Where(n => n.SiteId == 2), UtilizationGrouping.Site);

        //Assert
        await Assert.That(rows.Single().Utilization).IsNull();
    }

    [Test]
    public async Task Build_IsEmpty_WithoutNights(CancellationToken cancellationToken)
    {
        //Act
        IReadOnlyList<UtilizationRow> rows = UtilizationReport.Build([], UtilizationGrouping.Week);

        //Assert
        await Assert.That(rows).IsEmpty();
    }
    #endregion
}