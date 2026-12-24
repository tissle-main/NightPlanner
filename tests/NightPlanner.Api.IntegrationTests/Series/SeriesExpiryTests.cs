using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using NightPlanner.Api.Features.Notifications;
using NightPlanner.Api.Features.Plans;
using NightPlanner.Api.Features.Plans.Versions;
using NightPlanner.Api.Features.Series;
using NightPlanner.Api.Features.Series.Expire;
using NightPlanner.Api.Infrastructure.Paging;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Api.IntegrationTests.Jobs;
using NightPlanner.Api.IntegrationTests.Plans;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Programs;
using NightPlanner.Domain.Series;

namespace NightPlanner.Api.IntegrationTests.Series;

[ClassDataSource<PostgresContainer>(Shared = SharedType.PerTestSession)]
public sealed class SeriesExpiryTests(PostgresContainer thisPostgres)
{
    #region Static
    private static readonly DateTimeOffset Submitted = new(2099, 3, 5, 12, 0, 0, TimeSpan.Zero);

    private static async Task ExpireDueAsync(ApiFactory factory, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        SeriesExpiryHandler handler = scope.ServiceProvider.GetRequiredService<SeriesExpiryHandler>();
        foreach(int seriesId in await handler.FindDueAsync(cancellationToken))
        {
            await handler.HandleAsync(seriesId, cancellationToken);
        }
    }
    private static async Task ExpireAsync(ApiFactory factory, int seriesId, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<SeriesExpiryHandler>().HandleAsync(seriesId, cancellationToken);
    }
    private static async Task CompleteAsync(ApiFactory factory, int blockId, DateTimeOffset start, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        ObservationBlock block = await db.ObservationBlocks.SingleAsync(o => o.Id == blockId, cancellationToken);
        ScienceProgram program = await db.Programs.SingleAsync(p => p.Id == block.ProgramId, cancellationToken);
        block.Schedule(program);
        block.Start(start);
        block.Complete(program, start.AddHours(1));
        await db.SaveChangesAsync(cancellationToken);
    }
    private static async Task<PageResponse<NotificationResponse>> ListNotificationsAsync(
        ApiFactory factory,
        string userId,
        CancellationToken cancellationToken
    )
    {
        using HttpClient client = factory.CreateAuthenticatedClient(userId, Roles.PrincipalInvestigator);
        Uri uri = new("/api/notifications", UriKind.Relative);
        PageResponse<NotificationResponse>? page = await client.GetFromJsonAsync<PageResponse<NotificationResponse>>(uri, cancellationToken);
        return page!;
    }
    private static async Task<SeriesResponse> SubmitAsync(ApiFactory factory, PlanScenario scenario, CancellationToken cancellationToken)
    {
        //The nights of the instances are 5-7, 8-10, 11-13 and 14-16 March, and the scenario has the night of 14 March.
        using HttpClient owner = factory.CreateAuthenticatedClient(scenario.Owner, Roles.PrincipalInvestigator);
        using HttpResponseMessage response = await owner.SubmitSeriesAsync(
            programId: scenario.ProgramId,
            request: SeriesRequests.Example(scenario.TargetId, scenario.Capability, new DateOnly(2099, 3, 6)),
            cancellationToken: cancellationToken
        );
        return await response.ReadSeriesAsync(cancellationToken);
    }
    #endregion

    #region Instance
    private readonly FakeTimeProvider time = new(Submitted);

    private async Task<ApiFactory> StartApiAsync()
    {
        //A night is over when it has ended at every site, so the sites of other tests must not be in the database.
        ApiFactory factory = new()
        {
            Postgres = thisPostgres,
            Database = JobRequests.NewDatabase(),
            Time = this.time,
        };
        await factory.InitializeAsync();
        return factory;
    }

    [Test]
    public async Task Expire_FailsSeriesAndCancelsScheduledInstance_AsInSpecificationExample(CancellationToken cancellationToken)
    {
        //Arrange: the first instance is completed and the last one is in a published plan.
        await using ApiFactory factory = await StartApiAsync();
        PlanScenario scenario = await PlanScenario.CreateAsync(factory, cancellationToken);
        using HttpClient planner = factory.CreateAuthenticatedClient();
        SeriesResponse series = await SubmitAsync(factory, scenario, cancellationToken);
        await CompleteAsync(factory, series.Items[0].ObId, Submitted.AddDays(1), cancellationToken);
        Guid planId = await planner.PublishDraftAsync(scenario, cancellationToken);
        int reservedBefore = await scenario.ReservedMinutesAsync(factory, cancellationToken);
        string published = (await planner.GetSeriesAsync(series.Id, cancellationToken)).Statuses();

        //Act: the tokens issued before have expired by then.
        this.time.SetUtcNow(new DateTimeOffset(2099, 3, 13, 23, 59, 0, TimeSpan.Zero));
        await ExpireDueAsync(factory, cancellationToken);
        using HttpClient later = factory.CreateAuthenticatedClient();
        SeriesResponse onLastNight = await later.GetSeriesAsync(series.Id, cancellationToken);
        this.time.SetUtcNow(new DateTimeOffset(2099, 3, 14, 0, 0, 0, TimeSpan.Zero));
        await ExpireDueAsync(factory, cancellationToken);
        SeriesResponse failed = await later.GetSeriesAsync(series.Id, cancellationToken);
        PlanResponse? plan = await later.GetFromJsonAsync<PlanResponse>(new Uri(scenario.PublishedPlanPath, UriKind.Relative), cancellationToken);
        PlanVersionResponse version = await later.LatestVersionAsync(planId, cancellationToken);
        int reservedAfter = await scenario.ReservedMinutesAsync(factory, cancellationToken);
        PageResponse<NotificationResponse> own = await ListNotificationsAsync(factory, scenario.Owner, cancellationToken);
        PageResponse<NotificationResponse> foreign = await ListNotificationsAsync(factory, "another-pi", cancellationToken);

        //Assert
        await Assert.That((published, reservedBefore)).IsEqualTo(("Completed Pending Pending Scheduled", 60));
        await Assert.That((onLastNight.Statuses(), onLastNight.Status)).IsEqualTo(
            expected: ("Completed Missed Pending Scheduled", nameof(SeriesStatus.Active))
        );
        await Assert.That((failed.Statuses(), failed.Status)).IsEqualTo(("Completed Missed Missed Cancelled", nameof(SeriesStatus.Failed)));
        await Assert.That(plan!.Assignments.Count).IsEqualTo(0);
        await Assert.That((version.Number, version.Cause, version.Author)).IsEqualTo((2, nameof(PlanVersionCause.SeriesExpiry), null));
        await Assert.That(reservedAfter).IsEqualTo(0);
        await Assert.That(own.Items.Single().SeriesId).IsEqualTo(series.Id);
        await Assert.That(foreign.Total).IsEqualTo(0);
    }

    [Test]
    public async Task Expire_MissesScheduledInstance_WhenItWasNeverStarted(CancellationToken cancellationToken)
    {
        //Arrange: the last instance is in a published plan, and the others are completed.
        await using ApiFactory factory = await StartApiAsync();
        PlanScenario scenario = await PlanScenario.CreateAsync(factory, cancellationToken);
        using HttpClient planner = factory.CreateAuthenticatedClient();
        SeriesResponse series = await SubmitAsync(factory, scenario, cancellationToken);
        for(int i = 0; i < 3; i++)
        {
            await CompleteAsync(factory, series.Items[i].ObId, Submitted.AddDays(1 + (3 * i)), cancellationToken);
        }
        Guid planId = await planner.PublishDraftAsync(scenario, cancellationToken);
        int reservedBefore = await scenario.ReservedMinutesAsync(factory, cancellationToken);

        //Act: the tokens issued before have expired by then.
        this.time.SetUtcNow(new DateTimeOffset(2099, 3, 17, 12, 0, 0, TimeSpan.Zero));
        await ExpireDueAsync(factory, cancellationToken);
        using HttpClient later = factory.CreateAuthenticatedClient();
        SeriesResponse expired = await later.GetSeriesAsync(series.Id, cancellationToken);
        PlanVersionResponse version = await later.LatestVersionAsync(planId, cancellationToken);
        int reservedAfter = await scenario.ReservedMinutesAsync(factory, cancellationToken);

        //Assert
        await Assert.That((expired.Statuses(), expired.Status)).IsEqualTo(("Completed Completed Completed Missed", nameof(SeriesStatus.Active)));
        await Assert.That((version.Number, version.Cause)).IsEqualTo((2, nameof(PlanVersionCause.SeriesExpiry)));
        await Assert.That((reservedBefore, reservedAfter)).IsEqualTo((60, 0));
    }

    [Test]
    public async Task Expire_CreatesOneNotification_WhenRunSimultaneously(CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await StartApiAsync();
        PlanScenario scenario = await PlanScenario.CreateAsync(factory, cancellationToken);
        SeriesResponse series = await SubmitAsync(factory, scenario, cancellationToken);
        this.time.SetUtcNow(new DateTimeOffset(2099, 3, 12, 12, 0, 0, TimeSpan.Zero));

        //Act
        await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => ExpireAsync(factory, series.Id, cancellationToken)));
        using HttpClient planner = factory.CreateAuthenticatedClient();
        SeriesResponse failed = await planner.GetSeriesAsync(series.Id, cancellationToken);
        PageResponse<NotificationResponse> notifications = await ListNotificationsAsync(factory, scenario.Owner, cancellationToken);

        //Assert
        await Assert.That(failed.Statuses()).IsEqualTo("Missed Missed Cancelled Cancelled");
        await Assert.That(notifications.Total).IsEqualTo(1);
    }

    [Test]
    [Arguments("2099-03-14T12:00:00Z", "2099-03-14", "2099-03-14")]
    [Arguments("2099-03-14T23:00:00Z", "2099-03-14", "2099-03-15")]
    [Arguments("2099-03-15T01:59:00Z", "2099-03-14", "2099-03-15")]
    [Arguments("2099-03-15T02:00:00Z", "2099-03-15", "2099-03-15")]
    public async Task Calendar_KeepsNightOpenUntilItsEnd(string now, string open, string next, CancellationToken cancellationToken)
    {
        //Arrange: the night of 14 March lasts from 22:00 to 02:00.
        await using ApiFactory factory = await StartApiAsync();
        await PlanScenario.CreateAsync(factory, cancellationToken);
        DateTimeOffset moment = DateTimeOffset.Parse(now, System.Globalization.CultureInfo.InvariantCulture);
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        NightCalendar calendar = scope.ServiceProvider.GetRequiredService<NightCalendar>();

        //Act
        DateOnly? firstOpen = await calendar.FindFirstOpenAsync(moment, cancellationToken);
        DateOnly? nextNight = await calendar.FindNextAsync(moment, cancellationToken);

        //Assert
        await Assert.That(firstOpen).IsEqualTo(DateOnly.ParseExact(open, "O"));
        await Assert.That(nextNight).IsEqualTo(DateOnly.ParseExact(next, "O"));
    }

    [Test]
    [Timeout(60_000)]
    public async Task Worker_ExpiresSeriesByItself(CancellationToken cancellationToken)
    {
        //Arrange
        string database = JobRequests.NewDatabase();
        PlanScenario scenario;
        SeriesResponse series;
        await using(ApiFactory first = new()
        {
            Postgres = thisPostgres,
            Database = database,
            Time = this.time,
        })
        {
            await first.InitializeAsync();
            scenario = await PlanScenario.CreateAsync(first, cancellationToken);
            series = await SubmitAsync(first, scenario, cancellationToken);
        }
        this.time.SetUtcNow(new DateTimeOffset(2099, 3, 12, 12, 0, 0, TimeSpan.Zero));

        //Act
        await using ApiFactory second = new()
        {
            Postgres = thisPostgres,
            Database = database,
            Time = this.time,
            RunsJobs = true,
        };
        await second.InitializeAsync();
        using HttpClient planner = second.CreateAuthenticatedClient();
        SeriesResponse current = await planner.GetSeriesAsync(series.Id, cancellationToken);
        while(current.Status != nameof(SeriesStatus.Failed))
        {
            await Task.Delay(TimeSpan.FromMilliseconds(50), cancellationToken);
            current = await planner.GetSeriesAsync(series.Id, cancellationToken);
        }

        //Assert
        await Assert.That(current.Statuses()).IsEqualTo("Missed Missed Cancelled Cancelled");
    }
    #endregion
}