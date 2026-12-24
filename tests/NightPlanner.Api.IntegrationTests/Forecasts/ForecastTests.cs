using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NightPlanner.Api.Features.Forecasts;
using NightPlanner.Api.Features.Jobs;
using NightPlanner.Api.Features.Plans;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Api.IntegrationTests.Jobs;
using NightPlanner.Api.IntegrationTests.Plans;
using NightPlanner.Api.IntegrationTests.WeatherUpdates;
using NightPlanner.Api.Jobs;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Sites;
using NightPlanner.Domain.Targets;
using NightPlanner.Domain.Weather;

namespace NightPlanner.Api.IntegrationTests.Forecasts;

[ClassDataSource<PostgresContainer>(Shared = SharedType.PerTestSession)]
public sealed class ForecastTests(PostgresContainer thisPostgres)
{
    #region Static
    private const int NightHours = 4;

    private static async Task AddNextNightAsync(ApiFactory factory, PlanScenario scenario, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        DateTimeOffset start = PlanScenario.Dusk.AddDays(1);
        Site site = await db.Sites.SingleAsync(s => s.Id == scenario.SiteId, cancellationToken);
        Night night = new(site, start, start.AddHours(NightHours));
        Instrument instrument = await db.Instruments.SingleAsync(i => i.Id == scenario.InstrumentId, cancellationToken);
        night.Install(instrument, await db.Telescopes.SingleAsync(t => t.Id == scenario.TelescopeId, cancellationToken));
        db.Nights.Add(night);
        await db.SaveChangesAsync(cancellationToken);
        db.VisibilityWindows.Add(new VisibilityWindow(scenario.TargetId, night.Id, start, start.AddHours(NightHours)));
        db.WeatherForecastHours.AddRange(Enumerable.Range(0, NightHours).Select(
            h => new WeatherForecastHour(site.Id, start.AddHours(h), cloudCover: 10m, seeing: 0.8m, humidity: 40m, windSpeed: 5m)
        ));
        await db.SaveChangesAsync(cancellationToken);
    }
    private static Task<HttpResponseMessage> SubmitAsync(HttpClient client, string query, CancellationToken cancellationToken)
    {
        return client.PostAsync(new Uri($"/api/forecasts?{query}", UriKind.Relative), content: null, cancellationToken);
    }
    private static async Task<JobResponse> SubmitForJobAsync(HttpClient client, string query, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await SubmitAsync(client, query, cancellationToken);
        response.EnsureSuccessStatusCode();
        JobResponse? job = await response.Content.ReadFromJsonAsync<JobResponse>(cancellationToken);
        return job!;
    }
    private static async Task<int> CountPlansAsync(ApiFactory factory, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.NightPlans.CountAsync(cancellationToken);
    }
    private static string Describe(ForecastResult result)
    {
        return string.Join(' ', result.Nights.SelectMany(
            n => n.Assignments.Select(a => $"{n.Date.Day}:{a.ObId}{(a.Published ? "p" : string.Empty)}")
        ));
    }
    #endregion

    #region Instance
    private async Task<ApiFactory> StartApiAsync()
    {
        //A forecast covers all sites, so the sites of other tests must not be in the database.
        ApiFactory factory = new()
        {
            Postgres = thisPostgres,
            Database = JobRequests.NewDatabase(),
        };
        await factory.InitializeAsync();
        return factory;
    }

    [Test]
    public async Task Forecast_PlansNightsInOrder_AndChangesNothing(CancellationToken cancellationToken)
    {
        //Arrange: the first night has a published plan with an hour left, and the last block has to wait for one of that hour.
        await using ApiFactory factory = await StartApiAsync();
        PlanScenario scenario = await PlanScenario.CreateAsync(factory, cancellationToken);
        await AddNextNightAsync(factory, scenario, cancellationToken);
        using HttpClient planner = factory.CreateAuthenticatedClient();
        ObservationBlock published = scenario.Block(durationMinutes: 180);
        await PlanScenario.StoreAsync(factory, cancellationToken, published);
        await planner.PublishDraftAsync(scenario, cancellationToken);
        ObservationBlock first = scenario.Block();
        await PlanScenario.StoreAsync(factory, cancellationToken, first);
        ObservationBlock dependent = scenario.Block(durationMinutes: 120, predecessors: new Predecessor(first, LagMinutes: 0));
        ObservationBlock tooCloudy = scenario.Block(maxCloudCover: 5m);
        await PlanScenario.StoreAsync(factory, cancellationToken, dependent, tooCloudy);
        int plansBefore = await CountPlansAsync(factory, cancellationToken);

        //Act
        JobResponse queued = await SubmitForJobAsync(planner, "from=2099-03-14&nights=2&fairness=true", cancellationToken);
        await factory.RunJobsAsync(cancellationToken);
        JobResponse job = await planner.GetJobAsync(queued.JobId, cancellationToken);
        ForecastResult result = job.Result!.Value.Deserialize<ForecastResult>(JsonSerializerOptions.Web)!;
        ForecastProgramResponse program = result.Programs.Single();
        int reserved = await scenario.ReservedMinutesAsync(factory, cancellationToken);
        ObservationBlock stored = await factory.LoadBlockAsync(first.Id, cancellationToken);
        int plansAfter = await CountPlansAsync(factory, cancellationToken);

        //Assert
        await Assert.That((queued.Type, queued.Status, queued.Progress)).IsEqualTo((JobTypes.Forecast, nameof(JobStatus.Queued), 0m));
        await Assert.That((job.Status, job.Progress, job.Error)).IsEqualTo((nameof(JobStatus.Completed), 1m, null));
        await Assert.That(Describe(result)).IsEqualTo($"14:{published.Id}p 14:{first.Id} 15:{dependent.Id}");
        await Assert.That((program.PublishedMinutes, program.PlannedMinutes, program.PendingDemandMinutes)).IsEqualTo((180, 180, 240));
        await Assert.That(program.CompletionPercent).IsEqualTo(75m);
        await Assert.That((reserved, plansAfter)).IsEqualTo((180, plansBefore));
        await Assert.That(stored.Status).IsEqualTo(ObservationBlockStatus.Pending);
    }

    [Test]
    public async Task Submit_RejectsInvalidHorizon(CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await StartApiAsync();
        await PlanScenario.CreateAsync(factory, cancellationToken);
        using HttpClient planner = factory.CreateAuthenticatedClient();
        string[] queries =
        [
            "nights=0",
            "nights=31",
            "strategy=unknown",
            "from=2020-01-01",
            "from=2099-04-01",
            "from=9999-12-31",
        ];

        //Act
        List<string?> codes = [];
        foreach(string query in queries)
        {
            using HttpResponseMessage response = await SubmitAsync(planner, query, cancellationToken);
            codes.Add(response.StatusCode == HttpStatusCode.UnprocessableEntity ? await response.ReadCodeAsync(cancellationToken) : null);
        }
        using HttpClient investigator = factory.CreateAuthenticatedClient(role: Roles.PrincipalInvestigator);
        using HttpResponseMessage forbidden = await SubmitAsync(investigator, "nights=1", cancellationToken);

        //Assert
        string[] expected =
        [
            ForecastCodes.NightsInvalid,
            ForecastCodes.NightsInvalid,
            PlanCodes.StrategyUnknown,
            ForecastCodes.FromInvalid,
            ForecastCodes.HorizonEmpty,
            ForecastCodes.HorizonEmpty,
        ];
        await Assert.That(string.Join('\n', codes)).IsEqualTo(string.Join('\n', expected));
        await Assert.That(forbidden.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
    }
    #endregion
}