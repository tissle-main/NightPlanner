using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NightPlanner.Api.Features.Plans;
using NightPlanner.Api.Features.Plans.BuildDraft;
using NightPlanner.Api.Features.Sites;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Paging;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Programs;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Strategies;

namespace NightPlanner.Api.IntegrationTests.Plans;

[ClassDataSource<ApiFactory>(Shared = SharedType.PerTestSession)]
public sealed class BuildDraftTests(ApiFactory thisFactory)
{
    #region Static
    private static string Describe(PlanResponse plan)
    {
        IEnumerable<string> assignments = plan.Assignments.Select(
            a => string.Create(CultureInfo.InvariantCulture, $"{a.ObId}:{a.Start:HH:mm}-{a.End:HH:mm}")
        );
        return string.Join(' ', assignments);
    }
    private static async Task<string?> ReadCodeAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        JsonElement problem = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        return problem.GetProperty(DomainExceptionHandler.CodeExtension).GetString();
    }
    #endregion

    #region Instance
    private async Task<(HttpStatusCode Status, string? Code)> PostAsync(string path, CancellationToken cancellationToken)
    {
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        using HttpResponseMessage response = await client.PostAsync(new Uri(path, UriKind.Relative), content: null, cancellationToken);
        return (response.StatusCode, await ReadCodeAsync(response, cancellationToken));
    }

    [Test]
    public async Task Post_StoresDraftWithReasons_AndLeavesBlocksPending(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock first = scenario.Block();
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, first);
        ObservationBlock second = scenario.Block(durationMinutes: 30, maxCloudCover: 30m, new Predecessor(first, LagMinutes: 20));
        ObservationBlock cloudy = scenario.Block(maxCloudCover: 5m);
        ObservationBlock tooLong = scenario.Block(durationMinutes: 480);
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, second, cloudy, tooLong);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();

        //Act
        using HttpResponseMessage response = await client.PostAsync(
            requestUri: new Uri(scenario.PlansPath, UriKind.Relative),
            content: null,
            cancellationToken: cancellationToken
        );
        PlanResponse? built = await response.Content.ReadFromJsonAsync<PlanResponse>(cancellationToken);
        PlanResponse? stored = await client.GetFromJsonAsync<PlanResponse>(response.Headers.Location, cancellationToken);
        await using AsyncServiceScope scope = thisFactory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        ScienceProgram program = await db.Programs.AsNoTracking().SingleAsync(p => p.Id == scenario.ProgramId, cancellationToken);
        bool allPending = await db.ObservationBlocks.Where(o => o.ProgramId == scenario.ProgramId).AllAsync(
            predicate: o => o.Status == ObservationBlockStatus.Pending,
            cancellationToken: cancellationToken
        );

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(Describe(built!)).IsEqualTo($"{first.Id}:22:00-23:00 {second.Id}:23:20-23:50");
        await Assert.That(built!.Status).IsEqualTo(nameof(NightPlanStatus.Draft));
        await Assert.That(built.Strategy).IsEqualTo(PlanningStrategies.Default);
        await Assert.That(built.PlanValue).IsEqualTo(150m);
        await Assert.That(built.ElapsedMs).IsNotNull();
        await Assert.That(built.Unscheduled.Total).IsEqualTo(2);
        await Assert.That(built.Unscheduled.CountsByReason[UnscheduledReasons.Weather]).IsEqualTo(1);
        await Assert.That(built.Unscheduled.CountsByReason[UnscheduledReasons.NotVisible]).IsEqualTo(1);
        await Assert.That(Describe(stored!)).IsEqualTo(Describe(built));
        await Assert.That(allPending).IsTrue();
        await Assert.That(program.ReservedMinutes).IsEqualTo(0);
    }

    [Test]
    public async Task Post_OptimizesOrder_WhenRequested(CancellationToken cancellationToken)
    {
        //Arrange: the blocks alternate between two targets that are 5 minutes away from each other.
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        PlanScenario distant = scenario with
        {
            TargetId = await PlanScenario.AddDistantTargetAsync(thisFactory, scenario, cancellationToken),
        };
        ObservationBlock[] alternating =
        [
            scenario.Block(durationMinutes: 30),
            distant.Block(durationMinutes: 30),
            scenario.Block(durationMinutes: 30),
            distant.Block(durationMinutes: 30),
        ];
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, alternating);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();

        //Act
        PlanResponse plain = await scenario.BuildDraftAsync(client, cancellationToken);
        using HttpResponseMessage response = await client.PostAsync(
            requestUri: new Uri($"{scenario.PlansPath}?optimizeOrder=true", UriKind.Relative),
            content: null,
            cancellationToken: cancellationToken
        );
        PlanResponse? optimized = await response.Content.ReadFromJsonAsync<PlanResponse>(cancellationToken);

        //Assert
        await Assert.That(plain.Optimization).IsNull();
        await Assert.That(plain.Assignments[^1].End).IsEqualTo(PlanScenario.Dusk.AddMinutes(135));
        await Assert.That(optimized!.Assignments[^1].End).IsEqualTo(PlanScenario.Dusk.AddMinutes(125));
        await Assert.That(optimized.Optimization).IsEqualTo(new OrderOptimizationResponse(
            OverheadMinutesBefore: 15,
            OverheadMinutesReordered: 5,
            OverheadMinutesAfter: 5,
            PlanValueBefore: optimized.PlanValue,
            PlanValueAfter: optimized.PlanValue
        ));
    }

    [Test]
    public async Task Post_UsesCompletedPredecessor(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock completed = scenario.Block();
        await using(AsyncServiceScope scope = thisFactory.Services.CreateAsyncScope())
        {
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            ScienceProgram program = await db.Programs.SingleAsync(p => p.Id == scenario.ProgramId, cancellationToken);
            completed.Schedule(program);
            completed.Start(PlanScenario.Dusk.AddHours(-2));
            completed.Complete(program, PlanScenario.Dusk.AddHours(-1));
            db.ObservationBlocks.Add(completed);
            await db.SaveChangesAsync(cancellationToken);
        }
        ObservationBlock dependent = scenario.Block(durationMinutes: 60, maxCloudCover: 30m, new Predecessor(completed, LagMinutes: 90));
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, dependent);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();

        //Act
        using HttpResponseMessage response = await client.PostAsync(
            requestUri: new Uri(scenario.PlansPath, UriKind.Relative),
            content: null,
            cancellationToken: cancellationToken
        );
        PlanResponse? plan = await response.Content.ReadFromJsonAsync<PlanResponse>(cancellationToken);

        //Assert
        await Assert.That(Describe(plan!)).IsEqualTo($"{dependent.Id}:22:30-23:30");
    }

    [Test]
    public async Task GetUnscheduled_FiltersByReasonAndPages(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock[] cloudy = [scenario.Block(maxCloudCover: 5m), scenario.Block(maxCloudCover: 5m), scenario.Block(maxCloudCover: 5m)];
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, cloudy.Append(scenario.Block(durationMinutes: 480)).ToArray());
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        using HttpResponseMessage response = await client.PostAsync(
            requestUri: new Uri(scenario.PlansPath, UriKind.Relative),
            content: null,
            cancellationToken: cancellationToken
        );

        //Act
        PageResponse<UnscheduledBlockResponse>? page = await client.GetFromJsonAsync<PageResponse<UnscheduledBlockResponse>>(
            requestUri: new Uri($"{response.Headers.Location}/unscheduled?reason=WEATHER&page=2&pageSize=2", UriKind.Relative),
            cancellationToken: cancellationToken
        );

        //Assert
        await Assert.That(page!.Total).IsEqualTo(3);
        await Assert.That(page.Items.Single()).IsEqualTo(new UnscheduledBlockResponse(cloudy[2].Id, UnscheduledReasons.Weather));
    }

    [Test]
    public async Task Post_ReturnsConflict_WhenNightHasEnded(CancellationToken cancellationToken)
    {
        //Arrange
        DateTimeOffset dusk = new(2020, 3, 14, 22, 0, 0, TimeSpan.Zero);
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken, dusk);

        //Act
        (HttpStatusCode status, string? code) = await PostAsync($"/api/sites/{scenario.SiteId}/nights/2020-03-14/plans", cancellationToken);

        //Assert
        await Assert.That(status).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(code).IsEqualTo(ErrorCodes.NightEnded);
    }

    [Test]
    public async Task Post_ReturnsConflict_WhenNightHasPublishedPlan(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        await scenario.PublishEmptyPlanAsync(thisFactory, cancellationToken);

        //Act
        (HttpStatusCode status, string? code) = await PostAsync(scenario.PlansPath, cancellationToken);

        //Assert
        await Assert.That(status).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(code).IsEqualTo(PlanCodes.NightAlreadyPublished);
    }

    [Test]
    public async Task Post_RejectsUnknownSiteNightAndStrategy(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);

        //Act
        (HttpStatusCode Status, string? Code) site = await PostAsync("/api/sites/999999/nights/2099-03-14/plans", cancellationToken);
        (HttpStatusCode Status, string? Code) night = await PostAsync(
            path: $"/api/sites/{scenario.SiteId}/nights/2099-03-15/plans",
            cancellationToken: cancellationToken
        );
        (HttpStatusCode Status, string? Code) strategy = await PostAsync($"{scenario.PlansPath}?strategy=magic", cancellationToken);

        //Assert
        await Assert.That(site).IsEqualTo((HttpStatusCode.NotFound, SitesEndpoints.SiteNotFoundCode));
        await Assert.That(night).IsEqualTo((HttpStatusCode.NotFound, PlanCodes.NightNotFound));
        await Assert.That(strategy).IsEqualTo((HttpStatusCode.UnprocessableEntity, PlanCodes.StrategyUnknown));
    }

    [Test]
    [Arguments(Roles.Analyst)]
    [Arguments(Roles.Operator)]
    [Arguments(Roles.PrincipalInvestigator)]
    public async Task Drafts_AreForbidden_ForOtherRoles(string role, CancellationToken cancellationToken)
    {
        //Arrange
        using HttpClient client = thisFactory.CreateAuthenticatedClient(role: role);

        //Act
        using HttpResponseMessage build = await client.PostAsync(
            requestUri: new Uri("/api/sites/1/nights/2099-03-14/plans", UriKind.Relative),
            content: null,
            cancellationToken: cancellationToken
        );
        using HttpResponseMessage read = await client.GetAsync(
            requestUri: new Uri($"/api/plans/{Guid.NewGuid()}", UriKind.Relative),
            cancellationToken: cancellationToken
        );

        //Assert
        await Assert.That(build.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(read.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Get_ReturnsNotFound_ForUnknownPlan(CancellationToken cancellationToken)
    {
        //Arrange
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        string path = $"/api/plans/{Guid.NewGuid()}";

        //Act
        using HttpResponseMessage plan = await client.GetAsync(new Uri(path, UriKind.Relative), cancellationToken);
        using HttpResponseMessage unscheduled = await client.GetAsync(new Uri($"{path}/unscheduled", UriKind.Relative), cancellationToken);

        //Assert
        await Assert.That(plan.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(await ReadCodeAsync(unscheduled, cancellationToken)).IsEqualTo(PlanCodes.NotFound);
    }
    #endregion
}