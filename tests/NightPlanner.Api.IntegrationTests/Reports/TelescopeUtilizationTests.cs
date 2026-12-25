using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NightPlanner.Api.Features.Reports;
using NightPlanner.Api.Features.Reports.TelescopeUtilization;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Api.IntegrationTests.Plans;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Programs;
using NightPlanner.Domain.Sites;
using NightPlanner.Domain.Weather;

namespace NightPlanner.Api.IntegrationTests.Reports;

[ClassDataSource<ApiFactory>(Shared = SharedType.PerTestSession)]
public sealed class TelescopeUtilizationTests(ApiFactory thisFactory)
{
    #region Static
    private const int NightMinutes = 240;

    private static async Task<IReadOnlyList<TelescopeUtilizationRowResponse>> ReadAsync(
        HttpClient client,
        string parameters,
        CancellationToken cancellationToken
    )
    {
        Uri path = new($"/api/reports/telescope-utilization?{parameters}", UriKind.Relative);
        TelescopeUtilizationResponse? report = await client.GetFromJsonAsync<TelescopeUtilizationResponse>(path, cancellationToken);
        return report!.Items;
    }
    #endregion

    #region Instance
    private async Task<int> AddNightAsync(PlanScenario scenario, DateTimeOffset dusk, int forecastHours, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = thisFactory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Site site = await db.Sites.SingleAsync(s => s.Id == scenario.SiteId, cancellationToken);
        Night night = new(site, dusk, dusk.AddMinutes(NightMinutes));
        db.Nights.Add(night);
        IEnumerable<WeatherForecastHour> hours = Enumerable.Range(0, forecastHours).Select(
            h => new WeatherForecastHour(site.Id, dusk.AddHours(h), cloudCover: 10m, seeing: 0.8m, humidity: 40m, windSpeed: 5m)
        );
        db.WeatherForecastHours.AddRange(hours);
        await db.SaveChangesAsync(cancellationToken);
        return night.Id;
    }
    private async Task ObserveTwoNightsAsync(PlanScenario scenario, int secondNightId, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = thisFactory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        ScienceProgram program = await db.Programs.SingleAsync(p => p.Id == scenario.ProgramId, cancellationToken);
        DateTimeOffset first = PlanScenario.Dusk;
        DateTimeOffset second = first.AddDays(1);
        ObservationBlock completed = scenario.Block(durationMinutes: 60);
        ObservationBlock failed = scenario.Block(durationMinutes: 45);
        ObservationBlock running = scenario.Block(durationMinutes: 20);
        ObservationBlock scheduled = scenario.Block(durationMinutes: 30);
        ObservationBlock opportunity = ObservationBlock.CreateTargetOfOpportunity(
            targetId: scenario.TargetId,
            durationMinutes: 10,
            requiredCapabilities: [scenario.Capability],
            maxCloudCover: 30m,
            maxSeeing: 1.2m,
            windowStart: first,
            deadline: first.AddHours(4),
            submittedAt: first
        );
        db.ObservationBlocks.AddRange(completed, failed, running, scheduled, opportunity);
        await db.SaveChangesAsync(cancellationToken);

        //The failed block stays in the plan of the first night and is completed on the second one.
        NightPlan firstPlan = new(scenario.NightId, first.AddDays(-1));
        Assign(firstPlan, completed, first);
        Assign(firstPlan, failed, first.AddMinutes(60));
        Assign(firstPlan, running, first.AddMinutes(105));
        Assign(firstPlan, scheduled, first.AddMinutes(125));
        Assign(firstPlan, opportunity, first.AddMinutes(155));
        firstPlan.Publish(first.AddDays(-1));
        NightPlan draft = new(scenario.NightId, first.AddDays(-1));
        Assign(draft, completed, first);
        Assign(draft, scheduled, first.AddMinutes(125));
        NightPlan secondPlan = new(secondNightId, second.AddDays(-1));
        Assign(secondPlan, failed, second);
        secondPlan.Publish(second.AddDays(-1));
        secondPlan.Close(second.AddHours(4));
        db.NightPlans.AddRange(firstPlan, draft, secondPlan);

        completed.Schedule(program);
        completed.Start(first);
        completed.Complete(program, first.AddMinutes(60));
        failed.Schedule(program);
        failed.Start(first.AddMinutes(60));
        failed.Fail(program);
        failed.Schedule(program);
        failed.Start(second);
        failed.Complete(program, second.AddMinutes(45));
        running.Schedule(program);
        running.Start(first.AddMinutes(105));
        scheduled.Schedule(program);
        opportunity.Schedule(program: null);
        await db.SaveChangesAsync(cancellationToken);

        void Assign(NightPlan plan, ObservationBlock block, DateTimeOffset start)
        {
            plan.Assign(block.Id, scenario.TelescopeId, scenario.InstrumentId, start, start.AddMinutes(block.DurationMinutes));
        }
    }

    [Test]
    public async Task Get_CountsObservationsOfTheirNight(CancellationToken cancellationToken)
    {
        //Arrange: the last hour of the second night has no forecast.
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        int secondNightId = await AddNightAsync(scenario, PlanScenario.Dusk.AddDays(1), forecastHours: 3, cancellationToken);
        await ObserveTwoNightsAsync(scenario, secondNightId, cancellationToken);
        using HttpClient client = thisFactory.CreateAuthenticatedClient(role: Roles.Analyst);

        //Act
        IReadOnlyList<TelescopeUtilizationRowResponse> first = await ReadAsync(client, "from=2099-03-14&to=2099-03-15", cancellationToken);
        IReadOnlyList<TelescopeUtilizationRowResponse> second = await ReadAsync(client, "from=2099-03-15&to=2099-03-16", cancellationToken);
        IReadOnlyList<TelescopeUtilizationRowResponse> both = await ReadAsync(
            client: client,
            parameters: "from=2099-03-14&to=2099-03-16&groupBy=site",
            cancellationToken: cancellationToken
        );

        //Assert
        await Assert.That(first.Single(r => r.TelescopeId == scenario.TelescopeId)).IsEqualTo(
            expected: new TelescopeUtilizationRowResponse(
                SiteId: scenario.SiteId,
                TelescopeId: scenario.TelescopeId,
                WeekStart: null,
                NightMinutes: NightMinutes,
                ClosedMinutes: 0,
                CompletedMinutes: 60,
                ScheduledMinutes: 60,
                ArchivedMinutes: 0,
                Utilization: 0.5m
            )
        );
        await Assert.That(second.Single(r => r.TelescopeId == scenario.TelescopeId)).IsEqualTo(
            expected: new TelescopeUtilizationRowResponse(
                SiteId: scenario.SiteId,
                TelescopeId: scenario.TelescopeId,
                WeekStart: null,
                NightMinutes: NightMinutes,
                ClosedMinutes: 60,
                CompletedMinutes: 45,
                ScheduledMinutes: 0,
                ArchivedMinutes: 0,
                Utilization: 0.25m
            )
        );
        await Assert.That(both.Single(r => r.SiteId == scenario.SiteId)).IsEqualTo(
            expected: new TelescopeUtilizationRowResponse(
                SiteId: scenario.SiteId,
                TelescopeId: null,
                WeekStart: null,
                NightMinutes: 2 * NightMinutes,
                ClosedMinutes: 60,
                CompletedMinutes: 105,
                ScheduledMinutes: 60,
                ArchivedMinutes: 0,
                Utilization: 0.3929m
            )
        );
    }

    [Test]
    public async Task Get_GroupsByWeek_AndGivesNoUtilizationOfClosedWeek(CancellationToken cancellationToken)
    {
        //Arrange: no other test uses these dates. The first night is on Sunday, the second one has no forecast.
        DateTimeOffset sunday = new(2190, 3, 14, 22, 0, 0, TimeSpan.Zero);
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken, sunday);
        await AddNightAsync(scenario, sunday.AddDays(1), forecastHours: 0, cancellationToken);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();

        //Act
        IReadOnlyList<TelescopeUtilizationRowResponse> weeks = await ReadAsync(
            client: client,
            parameters: "from=2190-03-01&to=2190-04-01&groupBy=week",
            cancellationToken: cancellationToken
        );

        //Assert
        await Assert.That(weeks.Count).IsEqualTo(2);
        await Assert.That(weeks[0]).IsEqualTo(
            expected: new TelescopeUtilizationRowResponse(
                SiteId: null,
                TelescopeId: null,
                WeekStart: new DateOnly(2190, 3, 8),
                NightMinutes: NightMinutes,
                ClosedMinutes: 0,
                CompletedMinutes: 0,
                ScheduledMinutes: 0,
                ArchivedMinutes: 0,
                Utilization: 0m
            )
        );
        await Assert.That(weeks[1]).IsEqualTo(
            expected: new TelescopeUtilizationRowResponse(
                SiteId: null,
                TelescopeId: null,
                WeekStart: new DateOnly(2190, 3, 15),
                NightMinutes: NightMinutes,
                ClosedMinutes: NightMinutes,
                CompletedMinutes: 0,
                ScheduledMinutes: 0,
                ArchivedMinutes: 0,
                Utilization: null
            )
        );
    }

    [Test]
    [Arguments("", RequestErrors.FieldRequiredCode)]
    [Arguments("from=2099-03-14", RequestErrors.FieldRequiredCode)]
    [Arguments("from=2099-03-14&to=2099-03-14", ReportCodes.PeriodInvalid)]
    [Arguments("from=2099-03-14&to=2100-03-16", ReportCodes.PeriodInvalid)]
    [Arguments("from=2099-03-14&to=2099-03-15&groupBy=month", ReportCodes.GroupingInvalid)]
    [Arguments("from=2099-03-14&to=2099-03-15&groupBy=1", ReportCodes.GroupingInvalid)]
    public async Task Get_RejectsInvalidParameters(string parameters, string expectedCode, CancellationToken cancellationToken)
    {
        //Arrange
        using HttpClient client = thisFactory.CreateAuthenticatedClient();

        //Act
        using HttpResponseMessage response = await client.GetAsync(
            requestUri: new Uri($"/api/reports/telescope-utilization?{parameters}", UriKind.Relative),
            cancellationToken: cancellationToken
        );
        JsonElement problem = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(problem.GetProperty("errors")[0].GetProperty("code").GetString()).IsEqualTo(expectedCode);
    }

    [Test]
    [Arguments(Roles.PrincipalInvestigator, "telescope-utilization?from=2099-03-14&to=2099-03-15")]
    [Arguments(Roles.Operator, "telescope-utilization?from=2099-03-14&to=2099-03-15")]
    [Arguments(Roles.PrincipalInvestigator, "program-quotas")]
    [Arguments(Roles.Operator, "program-quotas")]
    public async Task Get_IsForbidden_ForOtherRoles(string role, string report, CancellationToken cancellationToken)
    {
        //Arrange
        using HttpClient client = thisFactory.CreateAuthenticatedClient(role: role);

        //Act
        using HttpResponseMessage response = await client.GetAsync(new Uri($"/api/reports/{report}", UriKind.Relative), cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
    }
    #endregion
}