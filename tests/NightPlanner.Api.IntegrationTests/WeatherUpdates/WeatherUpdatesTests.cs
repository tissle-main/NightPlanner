using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NightPlanner.Api.Features.Plans;
using NightPlanner.Api.Features.Plans.Replan;
using NightPlanner.Api.Features.Plans.Versions;
using NightPlanner.Api.Features.WeatherUpdates;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Observability;
using NightPlanner.Api.Infrastructure.Paging;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.IntegrationTests.Fakes;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Api.IntegrationTests.Plans;
using NightPlanner.Api.Jobs;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.ObservationBlocks;

namespace NightPlanner.Api.IntegrationTests.WeatherUpdates;

[ClassDataSource<PostgresContainer>(Shared = SharedType.PerTestSession)]
public sealed class WeatherUpdatesTests(PostgresContainer thisPostgres)
{
    #region Static
    private static string NewDatabase()
    {
        return $"weather_{Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture)}";
    }
    private static async Task<PlanResponse> PublishAsync(
        ApiFactory factory,
        PlanScenario scenario,
        CancellationToken cancellationToken,
        params ObservationBlock[] blocks
    )
    {
        await PlanScenario.StoreAsync(factory, cancellationToken, blocks);
        using HttpClient planner = factory.CreateAuthenticatedClient();
        PlanResponse draft = await scenario.BuildDraftAsync(planner, cancellationToken);
        using HttpResponseMessage response = await planner.PublishAsync(draft.PlanId, idempotencyKey: null, cancellationToken);
        response.EnsureSuccessStatusCode();
        return draft;
    }
    private static async Task<PlanResponse> ReadPlanAsync(ApiFactory factory, PlanScenario scenario, CancellationToken cancellationToken)
    {
        using HttpClient planner = factory.CreateAuthenticatedClient();
        PlanResponse? plan = await planner.GetFromJsonAsync<PlanResponse>(new Uri(scenario.PublishedPlanPath, UriKind.Relative), cancellationToken);
        return plan ?? throw new InvalidOperationException("The plan is empty.");
    }
    private static string Describe(int obId, DateTimeOffset start)
    {
        return string.Create(CultureInfo.InvariantCulture, $"{obId}@{start:HH:mm}");
    }
    private static async Task<decimal> ReadCloudCoverAsync(ApiFactory factory, PlanScenario scenario, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        IQueryable<decimal> cover = db.WeatherForecastHours.Where(h => h.SiteId == scenario.SiteId && h.Start == PlanScenario.Dusk).Select(
            h => h.CloudCover
        );
        return await cover.SingleAsync(cancellationToken);
    }
    private static async Task<BackgroundJob> LoadJobAsync(IServiceProvider services, Guid id, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.BackgroundJobs.AsNoTracking().SingleAsync(j => j.Id == id, cancellationToken);
    }
    private static async Task EnqueueAsync(
        ApiFactory factory,
        Guid id,
        string type,
        PlanScenario scenario,
        string payload,
        CancellationToken cancellationToken
    )
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        JobQueue queue = scope.ServiceProvider.GetRequiredService<JobQueue>();
        await queue.EnqueueAsync(id, type, FormattableString.Invariant($"site:{scenario.SiteId}"), payload, cancellationToken);
    }
    #endregion

    #region Instance
    private async Task<ApiFactory> CreateFactoryAsync(string? database = null, LogCollector? logs = null, TimeSpan retryDelay = default)
    {
        //A database of its own: the queue is shared by everything that uses the same database.
        ApiFactory factory = new()
        {
            Postgres = thisPostgres,
            Database = database ?? NewDatabase(),
            RunsJobs = logs is not null,
            Logs = logs,
            RetryDelay = retryDelay,
        };
        await factory.InitializeAsync();
        return factory;
    }

    [Test]
    public async Task Update_CreatesVersionOfSystem_OnlyWhenPlanChanges(CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await CreateFactoryAsync();
        PlanScenario scenario = await PlanScenario.CreateAsync(factory, cancellationToken);
        ObservationBlock moved = scenario.Block();
        ObservationBlock kept = scenario.Block(maxCloudCover: 80m);
        PlanResponse plan = await PublishAsync(factory, scenario, cancellationToken, moved, kept);
        using HttpClient client = factory.CreateOperator();
        using HttpClient planner = factory.CreateAuthenticatedClient();

        //Act: 40 % is too much for the first block only, 41 % changes nothing more.
        await client.SubmitCloudyHourAsync(scenario.SiteId, cancellationToken, cloudCover: 40m);
        await factory.RunJobsAsync(cancellationToken);
        await client.SubmitCloudyHourAsync(scenario.SiteId, cancellationToken, cloudCover: 41m);
        await factory.RunJobsAsync(cancellationToken);
        PageResponse<PlanVersionResponse> versions = await planner.ListVersionsAsync(plan.PlanId, cancellationToken);
        bool isCurrent = await planner.IsLatestVersionCurrentAsync(scenario, plan.PlanId, cancellationToken);

        //Assert
        await Assert.That(versions.Total).IsEqualTo(2);
        await Assert.That(versions.Items[0].Describe()).IsEqualTo($"2 Weather -: ~{moved.Id}@22:00>00:00 =1");
        await Assert.That(isCurrent).IsTrue();
    }

    [Test]
    public async Task Update_RemovesUnsuitableBlocksAndFillsFreeTime(CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await CreateFactoryAsync();
        PlanScenario scenario = await PlanScenario.CreateAsync(factory, cancellationToken);
        ObservationBlock removed = scenario.Block();
        ObservationBlock kept = scenario.Block(maxCloudCover: 80m);
        ObservationBlock waiting = scenario.Block(durationMinutes: 30, maxCloudCover: 80m);
        PlanResponse plan = await PublishAsync(factory, scenario, cancellationToken, removed, kept);
        await PlanScenario.StoreAsync(factory, cancellationToken, waiting);
        using HttpClient client = factory.CreateOperator();
        Guid updateId = Guid.NewGuid();

        //Act
        using HttpResponseMessage accepted = await client.SubmitWeatherAsync(
            siteId: scenario.SiteId,
            request: WeatherUpdateRequests.CloudyHour(updateId),
            cancellationToken: cancellationToken
        );
        WeatherUpdateResponse queued = await client.GetWeatherUpdateAsync(updateId, cancellationToken);
        await factory.RunJobsAsync(cancellationToken);
        WeatherUpdateResponse completed = await client.GetWeatherUpdateAsync(updateId, cancellationToken);
        ReplannedNightResponse night = completed.Result!.Nights.Single();
        PlanResponse changed = await ReadPlanAsync(factory, scenario, cancellationToken);
        IEnumerable<string> assigned = changed.Assignments.Select(a => Describe(a.ObId, a.Start));
        ObservationBlock replanned = await factory.LoadBlockAsync(removed.Id, cancellationToken);

        //Assert
        await Assert.That(accepted.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(accepted.Headers.Location?.ToString()).IsEqualTo($"/api/weather-updates/{updateId}");
        await Assert.That(queued.Status).IsEqualTo(nameof(JobStatus.Queued));
        await Assert.That(completed.Status).IsEqualTo(nameof(JobStatus.Completed));
        await Assert.That(night.PlanId).IsEqualTo(plan.PlanId);
        await Assert.That(night.Removed.Select(r => $"{Describe(r.ObId, r.Start)} {r.Rule}")).IsEquivalentTo([$"{removed.Id}@22:00 I4"]);
        await Assert.That(night.Added.Select(a => Describe(a.ObId, a.Start))).IsEquivalentTo([$"{waiting.Id}@22:00", $"{removed.Id}@00:00"]);
        await Assert.That(night.Unchanged).IsEqualTo(1);
        await Assert.That((night.PlanValueBefore, night.PlanValueAfter)).IsEqualTo((200m, 250m));
        await Assert.That(changed.PlanValue).IsEqualTo(250m);
        await Assert.That(assigned).IsEquivalentTo([$"{waiting.Id}@22:00", $"{kept.Id}@23:00", $"{removed.Id}@00:00"]);
        await Assert.That((replanned.Status, replanned.LastReturnReason)).IsEqualTo((ObservationBlockStatus.Scheduled, ReturnReason.Weather));
        await Assert.That(await scenario.ReservedMinutesAsync(factory, cancellationToken)).IsEqualTo(150);
    }

    [Test]
    public async Task Update_ReturnsBlockToPendingAndReleasesQuota_WhenNothingFits(CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await CreateFactoryAsync();
        PlanScenario scenario = await PlanScenario.CreateAsync(factory, cancellationToken);
        ObservationBlock block = scenario.Block(durationMinutes: 240);
        await PublishAsync(factory, scenario, cancellationToken, block);
        using HttpClient client = factory.CreateOperator();

        //Act
        await client.SubmitCloudyHourAsync(scenario.SiteId, cancellationToken, hour: 2);
        await factory.RunJobsAsync(cancellationToken);
        ObservationBlock returned = await factory.LoadBlockAsync(block.Id, cancellationToken);

        //Assert
        await Assert.That((returned.Status, returned.LastReturnReason)).IsEqualTo((ObservationBlockStatus.Pending, ReturnReason.Weather));
        await Assert.That((await ReadPlanAsync(factory, scenario, cancellationToken)).Assignments).IsEmpty();
        await Assert.That(await scenario.ReservedMinutesAsync(factory, cancellationToken)).IsEqualTo(0);
    }

    [Test]
    public async Task Update_IsProcessedOnce_WhenSentAgain(CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await CreateFactoryAsync();
        PlanScenario scenario = await PlanScenario.CreateAsync(factory, cancellationToken);
        using HttpClient client = factory.CreateOperator();
        Guid updateId = Guid.NewGuid();
        object request = WeatherUpdateRequests.CloudyHour(updateId);

        //Act
        IEnumerable<Task<HttpResponseMessage>> sent = Enumerable.Range(0, 4).Select(
            _ => client.SubmitWeatherAsync(scenario.SiteId, request, cancellationToken)
        );
        HttpResponseMessage[] simultaneous = await Task.WhenAll(sent);
        int runs = await factory.RunJobsAsync(cancellationToken);
        await client.SubmitCloudyHourAsync(scenario.SiteId, cancellationToken, cloudCover: 20m);
        await factory.RunJobsAsync(cancellationToken);
        using HttpResponseMessage repeated = await client.SubmitWeatherAsync(scenario.SiteId, request, cancellationToken);
        WeatherUpdateResponse? body = await repeated.Content.ReadFromJsonAsync<WeatherUpdateResponse>(cancellationToken);
        int runsAfterRepeat = await factory.RunJobsAsync(cancellationToken);
        using HttpResponseMessage reused = await client.SubmitWeatherAsync(
            siteId: scenario.SiteId,
            request: WeatherUpdateRequests.CloudyHour(updateId, cloudCover: 71m),
            cancellationToken: cancellationToken
        );

        //Assert
        await Assert.That(simultaneous.All(r => r.StatusCode == HttpStatusCode.Accepted)).IsTrue();
        await Assert.That((runs, runsAfterRepeat)).IsEqualTo((1, 0));
        await Assert.That((repeated.StatusCode, body!.Status)).IsEqualTo((HttpStatusCode.Accepted, nameof(JobStatus.Completed)));
        await Assert.That(await ReadCloudCoverAsync(factory, scenario, cancellationToken)).IsEqualTo(20m);
        await Assert.That(reused.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(await reused.ReadCodeAsync(cancellationToken)).IsEqualTo(WeatherUpdateCodes.IdReused);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    [Timeout(60_000)]
    public async Task Update_IsProcessedAfterRestart(bool interrupted, CancellationToken cancellationToken)
    {
        //Arrange: the first instance accepts the update and stops before it is processed, or in the middle of it.
        string database = NewDatabase();
        Guid updateId;
        string correlationId;
        PlanScenario scenario;
        await using(ApiFactory first = await CreateFactoryAsync(database))
        {
            scenario = await PlanScenario.CreateAsync(first, cancellationToken);
            await PublishAsync(first, scenario, cancellationToken, scenario.Block());
            using HttpClient client = first.CreateOperator();
            updateId = Guid.NewGuid();
            using HttpResponseMessage accepted = await client.SubmitWeatherAsync(
                siteId: scenario.SiteId,
                request: WeatherUpdateRequests.CloudyHour(updateId),
                cancellationToken: cancellationToken
            );
            correlationId = accepted.Headers.GetValues(CorrelationId.HeaderName).Single();
            if(interrupted)
            {
                await using AsyncServiceScope scope = first.Services.CreateAsyncScope();
                AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                BackgroundJob job = await db.BackgroundJobs.SingleAsync(j => j.Id == updateId, cancellationToken);
                job.Start(DateTimeOffset.UtcNow);
                await db.SaveChangesAsync(cancellationToken);
            }
        }

        //Act
        using LogCollector logs = new();
        Task<LogEntry> finished = logs.Expect($"Job {updateId} of type {JobTypes.WeatherUpdate} finished");
        await using ApiFactory second = await CreateFactoryAsync(database, logs);
        LogEntry entry = await finished.WaitAsync(cancellationToken);
        using HttpClient reader = second.CreateOperator();
        WeatherUpdateResponse update = await reader.GetWeatherUpdateAsync(updateId, cancellationToken);
        PlanResponse plan = await ReadPlanAsync(second, scenario, cancellationToken);

        //Assert
        await Assert.That(update.Status).IsEqualTo(nameof(JobStatus.Completed));
        await Assert.That(update.Attempts).IsEqualTo(interrupted ? 2 : 1);
        await Assert.That(entry.TraceId).IsEqualTo(correlationId);
        await Assert.That(plan.Assignments.Single().Start).IsEqualTo(PlanScenario.Dusk.AddHours(1));
    }

    [Test]
    public async Task Updates_OfOneSiteRunInOrder_AndDoNotBlockOtherSites(CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await CreateFactoryAsync();
        PlanScenario busy = await PlanScenario.CreateAsync(factory, cancellationToken);
        PlanScenario free = await PlanScenario.CreateAsync(factory, cancellationToken);
        using HttpClient client = factory.CreateOperator();
        Guid first = await client.SubmitCloudyHourAsync(busy.SiteId, cancellationToken, cloudCover: 60m);
        Guid second = await client.SubmitCloudyHourAsync(busy.SiteId, cancellationToken, cloudCover: 50m);
        Guid other = await client.SubmitCloudyHourAsync(free.SiteId, cancellationToken);
        JobRunner runner = factory.Services.GetRequiredService<JobRunner>();
        string partition = FormattableString.Invariant($"site:{busy.SiteId}");

        //Act: another worker is busy with the first site.
        List<string> whileBusy = [];
        Guid[] updates = [first, second, other];
        await using(AsyncServiceScope scope = factory.Services.CreateAsyncScope())
        {
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.OpenConnectionAsync(cancellationToken);
            await db.TryLockRunAsync(partition, cancellationToken);
            await factory.RunJobsAsync(cancellationToken);
            foreach(Guid id in updates)
            {
                whileBusy.Add((await client.GetWeatherUpdateAsync(id, cancellationToken)).Status);
            }
            await db.UnlockRunAsync(partition);
        }
        await runner.RunNextAsync(cancellationToken);
        decimal afterFirst = await ReadCloudCoverAsync(factory, busy, cancellationToken);
        await runner.RunNextAsync(cancellationToken);
        decimal afterSecond = await ReadCloudCoverAsync(factory, busy, cancellationToken);

        //Assert
        await Assert.That(string.Join(' ', whileBusy)).IsEqualTo("Queued Queued Completed");
        await Assert.That((afterFirst, afterSecond)).IsEqualTo((60m, 50m));
    }

    [Test]
    [Arguments(JobTypes.WeatherUpdate, ErrorCodes.ForecastCloudCoverInvalid, 1)]
    [Arguments("unknown", JobCodes.Failed, BackgroundJob.MaxAttempts)]
    public async Task FailedJob_DoesNotStopNextOnes(string type, string expectedCode, int expectedAttempts, CancellationToken cancellationToken)
    {
        //Arrange: a rule of the domain fails at once, an unexpected error is retried first.
        await using ApiFactory factory = await CreateFactoryAsync();
        PlanScenario scenario = await PlanScenario.CreateAsync(factory, cancellationToken);
        Guid broken = Guid.NewGuid();
        string payload = string.Create(CultureInfo.InvariantCulture, $$"""
            {"siteId": {{scenario.SiteId}}, "hours": [
                {"start": "{{PlanScenario.Dusk:O}}", "cloudCover": 500, "seeing": 1, "humidity": 1, "windSpeed": 1}
            ]}
            """);
        await EnqueueAsync(factory, broken, type, scenario, payload, cancellationToken);
        using HttpClient client = factory.CreateOperator();
        Guid next = await client.SubmitCloudyHourAsync(scenario.SiteId, cancellationToken);

        //Act
        await factory.RunJobsAsync(cancellationToken);
        BackgroundJob failed = await LoadJobAsync(factory.Services, broken, cancellationToken);
        WeatherUpdateResponse completed = await client.GetWeatherUpdateAsync(next, cancellationToken);

        //Assert
        await Assert.That((failed.Status, failed.ErrorCode, failed.Attempts)).IsEqualTo((JobStatus.Failed, expectedCode, expectedAttempts));
        await Assert.That(completed.Status).IsEqualTo(nameof(JobStatus.Completed));
        await Assert.That(await ReadCloudCoverAsync(factory, scenario, cancellationToken)).IsEqualTo(70m);
    }

    [Test]
    public async Task FailedAttempt_IsRepeatedLater_AndNextUpdatesOfSiteWait(CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await CreateFactoryAsync(retryDelay: TimeSpan.FromHours(1));
        PlanScenario scenario = await PlanScenario.CreateAsync(factory, cancellationToken);
        Guid broken = Guid.NewGuid();
        await EnqueueAsync(factory, broken, type: "unknown", scenario, payload: "{}", cancellationToken);
        using HttpClient client = factory.CreateOperator();
        Guid next = await client.SubmitCloudyHourAsync(scenario.SiteId, cancellationToken);

        //Act
        int runs = await factory.RunJobsAsync(cancellationToken);
        BackgroundJob waiting = await LoadJobAsync(factory.Services, broken, cancellationToken);
        WeatherUpdateResponse blocked = await client.GetWeatherUpdateAsync(next, cancellationToken);

        //Assert
        await Assert.That(runs).IsEqualTo(1);
        await Assert.That((waiting.Status, waiting.Attempts)).IsEqualTo((JobStatus.Queued, 1));
        await Assert.That(waiting.RetryAt >= waiting.StartedAt!.Value.AddHours(1)).IsTrue();
        await Assert.That(blocked.Status).IsEqualTo(nameof(JobStatus.Queued));
    }

    [Test]
    [Arguments(OvertakenJobHandler.FailingType)]
    [Arguments(OvertakenJobHandler.CompletingType)]
    public async Task Job_KeepsResultOfWorkerThatTookItOver(string type, CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await CreateFactoryAsync();
        await using WebApplicationFactory<Program> extended = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.AddKeyedScoped<IJobHandler, OvertakenJobHandler>(type);
            });
        });
        PlanScenario scenario = await PlanScenario.CreateAsync(factory, cancellationToken);
        Guid id = Guid.NewGuid();
        await EnqueueAsync(factory, id, type, scenario, payload: "{}", cancellationToken);
        JobRunner runner = extended.Services.GetRequiredService<JobRunner>();

        //Act
        await runner.RunNextAsync(cancellationToken);
        bool ranAgain = await runner.RunNextAsync(cancellationToken);
        BackgroundJob job = await LoadJobAsync(extended.Services, id, cancellationToken);

        //Assert
        await Assert.That(ranAgain).IsFalse();
        await Assert.That((job.Status, job.Attempts, job.Result)).IsEqualTo((JobStatus.Completed, 2, OvertakenJobHandler.WinnerResult));
    }

    [Test]
    [Repeat(4)]
    public async Task Update_KeepsPlanConsistent_WithSimultaneousPublicationAndManualChanges(CancellationToken cancellationToken)
    {
        //Arrange: a draft that the new forecast makes invalid, and blocks that planners try to add to the cloudy hour of another site.
        await using ApiFactory factory = await CreateFactoryAsync();
        PlanScenario published = await PlanScenario.CreateAsync(factory, cancellationToken);
        PlanScenario drafted = await PlanScenario.CreateAsync(factory, cancellationToken);
        using HttpClient planner = factory.CreateAuthenticatedClient();
        using HttpClient client = factory.CreateOperator();
        PlanResponse plan = await PublishAsync(factory, published, cancellationToken);
        ObservationBlock[] added = [published.Block(), published.Block()];
        await PlanScenario.StoreAsync(factory, cancellationToken, [..added, drafted.Block()]);
        PlanResponse draft = await drafted.BuildDraftAsync(planner, cancellationToken);
        await client.SubmitCloudyHourAsync(published.SiteId, cancellationToken);
        await client.SubmitCloudyHourAsync(drafted.SiteId, cancellationToken);

        //Act
        List<Task<HttpResponseMessage>> requests = [planner.PublishAsync(draft.PlanId, idempotencyKey: null, cancellationToken)];
        requests.AddRange(added.Select(b =>
        {
            object assignment = new { obId = b.Id, published.TelescopeId, published.InstrumentId, start = PlanScenario.Dusk };
            return planner.ChangeAsync(plan.PlanId, new { add = new[] { assignment } }, cancellationToken);
        }));
        Task<int[]> runs = Task.WhenAll(factory.RunJobsAsync(cancellationToken), factory.RunJobsAsync(cancellationToken));
        HttpResponseMessage[] responses = await Task.WhenAll(requests);
        await runs;
        await factory.RunJobsAsync(cancellationToken);
        PlanResponse changed = await ReadPlanAsync(factory, published, cancellationToken);
        using HttpResponseMessage second = await planner.GetAsync(new Uri(drafted.PublishedPlanPath, UriKind.Relative), cancellationToken);
        PlanResponse? late = second.IsSuccessStatusCode ? await second.Content.ReadFromJsonAsync<PlanResponse>(cancellationToken) : null;
        DateTimeOffset clear = PlanScenario.Dusk.AddHours(1);

        //Assert
        await Assert.That(responses.All(r => r.StatusCode is HttpStatusCode.OK or HttpStatusCode.Conflict)).IsTrue();
        await Assert.That(second.IsSuccessStatusCode).IsEqualTo(responses[0].IsSuccessStatusCode);
        await Assert.That(changed.Assignments.All(a => a.Start >= clear)).IsTrue();
        await Assert.That(late is null || late.Assignments.All(a => a.Start >= clear)).IsTrue();
        await Assert.That(await published.ReservedMinutesAsync(factory, cancellationToken)).IsEqualTo(60 * changed.Assignments.Count);
        await Assert.That(await drafted.ReservedMinutesAsync(factory, cancellationToken)).IsEqualTo(60 * (late?.Assignments.Count ?? 0));
    }

    [Test]
    public async Task Submit_RejectsInvalidRequests(CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await CreateFactoryAsync();
        PlanScenario scenario = await PlanScenario.CreateAsync(factory, cancellationToken);
        using HttpClient client = factory.CreateOperator();
        using HttpClient analyst = factory.CreateAuthenticatedClient(role: Roles.Analyst);
        using HttpClient planner = factory.CreateAuthenticatedClient();
        object valid = new { start = PlanScenario.Dusk, cloudCover = 10, seeing = 1, humidity = 10, windSpeed = 1 };
        object[] bodies =
        [
            new { hours = new[] { valid } },
            new { updateId = Guid.Empty, hours = new[] { valid } },
            new { updateId = Guid.NewGuid() },
            new { updateId = Guid.NewGuid(), hours = Array.Empty<object>() },
            new { updateId = Guid.NewGuid(), hours = Enumerable.Repeat(valid, 169) },
            new { updateId = Guid.NewGuid(), hours = new object?[] { null } },
            new { updateId = Guid.NewGuid(), hours = new[] { new { start = PlanScenario.Dusk } } },
            new { updateId = Guid.NewGuid(), hours = new[] { valid, valid } },
            WeatherUpdateRequests.CloudyHour(Guid.NewGuid(), cloudCover: 101m),
        ];

        //Act
        List<string?> codes = [];
        foreach(object body in bodies)
        {
            using HttpResponseMessage response = await client.SubmitWeatherAsync(scenario.SiteId, body, cancellationToken);
            codes.Add(response.StatusCode == HttpStatusCode.UnprocessableEntity ? await response.ReadCodeAsync(cancellationToken) : "accepted");
        }
        object request = WeatherUpdateRequests.CloudyHour(Guid.NewGuid());
        using HttpResponseMessage noSite = await client.SubmitWeatherAsync(siteId: -1, request, cancellationToken);
        using HttpResponseMessage byPlanner = await planner.SubmitWeatherAsync(scenario.SiteId, request, cancellationToken);
        Uri unknown = new($"/api/weather-updates/{Guid.NewGuid()}", UriKind.Relative);
        using HttpResponseMessage notFound = await planner.GetAsync(unknown, cancellationToken);
        using HttpResponseMessage byAnalyst = await analyst.GetAsync(unknown, cancellationToken);

        //Assert
        await Assert.That(codes.All(c => c == ProblemResults.ValidationFailedCode)).IsTrue();
        await Assert.That(noSite.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(byPlanner.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(notFound.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(byAnalyst.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(await factory.RunJobsAsync(cancellationToken)).IsEqualTo(0);
    }
    #endregion
}