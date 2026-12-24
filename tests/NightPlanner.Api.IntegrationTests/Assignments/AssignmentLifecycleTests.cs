using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using NightPlanner.Api.Features.Assignments;
using NightPlanner.Api.Features.Plans;
using NightPlanner.Api.Features.Plans.Versions;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Api.IntegrationTests.Plans;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Programs;

namespace NightPlanner.Api.IntegrationTests.Assignments;

[ClassDataSource<ApiFactory>(Shared = SharedType.PerTestSession)]
public sealed class AssignmentLifecycleTests(ApiFactory thisFactory)
{
    #region Static
    private static Task<HttpResponseMessage> PostAsync(HttpClient client, int assignmentId, string action, CancellationToken cancellationToken)
    {
        Uri uri = new(FormattableString.Invariant($"/api/assignments/{assignmentId}/{action}"), UriKind.Relative);
        return client.PostAsync(uri, content: null, cancellationToken);
    }
    private static async Task<AssignmentResponse> ChangeAsync(
        HttpClient client,
        int assignmentId,
        string action,
        CancellationToken cancellationToken
    )
    {
        using HttpResponseMessage response = await PostAsync(client, assignmentId, action, cancellationToken);
        response.EnsureSuccessStatusCode();
        AssignmentResponse? changed = await response.Content.ReadFromJsonAsync<AssignmentResponse>(cancellationToken);
        return changed!;
    }
    private static async Task<PlanResponse> ReadPlanAsync(HttpClient client, PlanScenario scenario, CancellationToken cancellationToken)
    {
        PlanResponse? plan = await client.GetFromJsonAsync<PlanResponse>(new Uri(scenario.PublishedPlanPath, UriKind.Relative), cancellationToken);
        return plan!;
    }
    private static async Task<(int Used, int Reserved)> ReadQuotaAsync(
        ApiFactory factory,
        PlanScenario scenario,
        CancellationToken cancellationToken
    )
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        ScienceProgram program = await db.Programs.AsNoTracking().SingleAsync(p => p.Id == scenario.ProgramId, cancellationToken);
        return (program.UsedMinutes, program.ReservedMinutes);
    }
    #endregion

    #region Instance
    private readonly FakeTimeProvider time = new(PlanScenario.Dusk.AddHours(-1));

    private async Task<ApiFactory> StartApiAsync()
    {
        //The shared factory has already applied the migrations, so the hosts with their own time do not race for them.
        ApiFactory factory = new()
        {
            Postgres = thisFactory.Postgres,
            Time = this.time,
        };
        await factory.InitializeAsync();
        return factory;
    }

    [Test]
    public async Task Complete_MovesReservedMinutesToUsed(CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await StartApiAsync();
        PlanScenario scenario = await PlanScenario.CreateAsync(factory, cancellationToken);
        await PlanScenario.StoreAsync(factory, cancellationToken, scenario.Block());
        using HttpClient planner = factory.CreateAuthenticatedClient();
        using HttpClient telescopeOperator = factory.CreateAuthenticatedClient("operator", Roles.Operator);
        await planner.PublishDraftAsync(scenario, cancellationToken);
        int assignmentId = (await ReadPlanAsync(planner, scenario, cancellationToken)).Assignments.Single().AssignmentId;

        //Act
        this.time.SetUtcNow(PlanScenario.Dusk);
        AssignmentResponse started = await ChangeAsync(telescopeOperator, assignmentId, "start", cancellationToken);
        (int Used, int Reserved) quotaInProgress = await ReadQuotaAsync(factory, scenario, cancellationToken);
        this.time.Advance(TimeSpan.FromMinutes(62.5));
        AssignmentResponse completed = await ChangeAsync(telescopeOperator, assignmentId, "complete", cancellationToken);
        (int Used, int Reserved) quotaCompleted = await ReadQuotaAsync(factory, scenario, cancellationToken);
        PlanResponse plan = await ReadPlanAsync(planner, scenario, cancellationToken);

        //Assert
        await Assert.That((started.Status, started.StartedAt)).IsEqualTo((nameof(ObservationBlockStatus.InProgress), PlanScenario.Dusk));
        await Assert.That(quotaInProgress).IsEqualTo((0, 60));
        await Assert.That(completed.Status).IsEqualTo(nameof(ObservationBlockStatus.Completed));
        await Assert.That(completed.CompletedAt).IsEqualTo(PlanScenario.Dusk.AddMinutes(62));
        await Assert.That(quotaCompleted).IsEqualTo((60, 0));
        await Assert.That((plan.Assignments.Count, plan.Version)).IsEqualTo((1, 1));
    }

    [Test]
    public async Task Fail_ReleasesQuotaAndFreesPlaceInPlan(CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await StartApiAsync();
        PlanScenario scenario = await PlanScenario.CreateAsync(factory, cancellationToken);
        ObservationBlock failing = scenario.Block();
        ObservationBlock other = scenario.Block();
        await PlanScenario.StoreAsync(factory, cancellationToken, failing, other);
        using HttpClient planner = factory.CreateAuthenticatedClient();
        using HttpClient telescopeOperator = factory.CreateAuthenticatedClient("operator-7", Roles.Operator);
        Guid planId = await planner.PublishDraftAsync(scenario, cancellationToken);
        PlanResponse published = await ReadPlanAsync(planner, scenario, cancellationToken);
        int assignmentId = published.Assignments.Single(a => a.ObId == failing.Id).AssignmentId;
        this.time.SetUtcNow(PlanScenario.Dusk);
        await ChangeAsync(telescopeOperator, assignmentId, "start", cancellationToken);

        //Act
        this.time.Advance(TimeSpan.FromMinutes(20));
        AssignmentResponse failed = await ChangeAsync(telescopeOperator, assignmentId, "fail", cancellationToken);
        PlanVersionResponse version = await planner.LatestVersionAsync(planId, cancellationToken);
        (int Used, int Reserved) quota = await ReadQuotaAsync(factory, scenario, cancellationToken);
        ObservationBlock stored = await factory.LoadBlockAsync(failing.Id, cancellationToken);
        using HttpResponseMessage repeated = await PostAsync(telescopeOperator, assignmentId, "fail", cancellationToken);
        object retry = new
        {
            add = new[] { new { obId = failing.Id, scenario.TelescopeId, scenario.InstrumentId, start = PlanScenario.Dusk.AddHours(2) } },
        };
        using HttpResponseMessage retried = await planner.ChangeAsync(planId, retry, cancellationToken);
        string? repeatedCode = await repeated.ReadCodeAsync(cancellationToken);

        //Assert
        await Assert.That((failed.Status, failed.FailedAttempts, failed.StartedAt)).IsEqualTo((nameof(ObservationBlockStatus.Pending), 1, null));
        await Assert.That(stored.LastReturnReason).IsEqualTo(ReturnReason.Failed);
        await Assert.That(quota).IsEqualTo((0, 60));
        await Assert.That(version.Describe()).IsEqualTo($"2 Failure operator-7: -{failing.Id}@22:00 =1");
        await Assert.That(repeated.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(repeatedCode).IsEqualTo(AssignmentCodes.NotFound);
        await Assert.That(retried.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    [Arguments(-1, ErrorCodes.NightNotStarted)]
    [Arguments(4 * 60, ErrorCodes.NightEnded)]
    public async Task Start_ReturnsConflict_OutsideNight(int minute, string expectedCode, CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await StartApiAsync();
        PlanScenario scenario = await PlanScenario.CreateAsync(factory, cancellationToken);
        ObservationBlock block = scenario.Block();
        await PlanScenario.StoreAsync(factory, cancellationToken, block);
        using HttpClient planner = factory.CreateAuthenticatedClient();
        await planner.PublishDraftAsync(scenario, cancellationToken);
        int assignmentId = (await ReadPlanAsync(planner, scenario, cancellationToken)).Assignments.Single().AssignmentId;
        this.time.SetUtcNow(PlanScenario.Dusk.AddMinutes(minute));
        using HttpClient telescopeOperator = factory.CreateAuthenticatedClient("operator", Roles.Operator);

        //Act
        using HttpResponseMessage response = await PostAsync(telescopeOperator, assignmentId, "start", cancellationToken);
        ObservationBlock stored = await factory.LoadBlockAsync(block.Id, cancellationToken);
        string? code = await response.ReadCodeAsync(cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(code).IsEqualTo(expectedCode);
        await Assert.That(stored.Status).IsEqualTo(ObservationBlockStatus.Scheduled);
    }

    [Test]
    public async Task Transitions_ReturnConflict_WhenNotAllowed(CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await StartApiAsync();
        PlanScenario scenario = await PlanScenario.CreateAsync(factory, cancellationToken);
        await PlanScenario.StoreAsync(factory, cancellationToken, scenario.Block());
        using HttpClient planner = factory.CreateAuthenticatedClient();
        using HttpClient telescopeOperator = factory.CreateAuthenticatedClient("operator", Roles.Operator);
        PlanResponse draft = await scenario.BuildDraftAsync(planner, cancellationToken);
        int assignmentId = draft.Assignments.Single().AssignmentId;

        //Act
        using HttpResponseMessage inDraft = await PostAsync(telescopeOperator, assignmentId, "start", cancellationToken);
        using HttpResponseMessage publication = await planner.PublishAsync(draft.PlanId, idempotencyKey: null, cancellationToken);
        this.time.SetUtcNow(PlanScenario.Dusk);
        using HttpResponseMessage notStarted = await PostAsync(telescopeOperator, assignmentId, "complete", cancellationToken);
        string? inDraftCode = await inDraft.ReadCodeAsync(cancellationToken);
        string? notStartedCode = await notStarted.ReadCodeAsync(cancellationToken);

        //Assert
        await Assert.That(publication.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(inDraft.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(inDraftCode).IsEqualTo(ErrorCodes.PlanInvalidTransition);
        await Assert.That(notStarted.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(notStartedCode).IsEqualTo(ErrorCodes.ObInvalidTransition);
    }

    [Test]
    public async Task Start_ReturnsConflict_WhileTelescopeIsBusy(CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await StartApiAsync();
        PlanScenario scenario = await PlanScenario.CreateAsync(factory, cancellationToken);
        await PlanScenario.StoreAsync(factory, cancellationToken, scenario.Block(), scenario.Block());
        using HttpClient planner = factory.CreateAuthenticatedClient();
        using HttpClient telescopeOperator = factory.CreateAuthenticatedClient("operator", Roles.Operator);
        await planner.PublishDraftAsync(scenario, cancellationToken);
        int[] ids = (await ReadPlanAsync(planner, scenario, cancellationToken)).Assignments.Select(a => a.AssignmentId).ToArray();
        this.time.SetUtcNow(PlanScenario.Dusk);
        await ChangeAsync(telescopeOperator, ids[0], "start", cancellationToken);
        this.time.Advance(TimeSpan.FromMinutes(60));

        //Act
        using HttpResponseMessage busy = await PostAsync(telescopeOperator, ids[1], "start", cancellationToken);
        await ChangeAsync(telescopeOperator, ids[0], "complete", cancellationToken);
        using HttpResponseMessage free = await PostAsync(telescopeOperator, ids[1], "start", cancellationToken);
        string? busyCode = await busy.ReadCodeAsync(cancellationToken);

        //Assert
        await Assert.That(busy.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(busyCode).IsEqualTo(ErrorCodes.TelescopeBusy);
        await Assert.That(free.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    [Arguments("fail", 40, HttpStatusCode.Conflict)]
    [Arguments("complete", 29, HttpStatusCode.Conflict)]
    [Arguments("complete", 30, HttpStatusCode.OK)]
    public async Task Start_WaitsForPredecessorAndLag(
        string predecessorEnd,
        int minutesAfterEnd,
        HttpStatusCode expectedStatus,
        CancellationToken cancellationToken
    )
    {
        //Arrange
        await using ApiFactory factory = await StartApiAsync();
        PlanScenario scenario = await PlanScenario.CreateAsync(factory, cancellationToken);
        ObservationBlock first = scenario.Block();
        await PlanScenario.StoreAsync(factory, cancellationToken, first);
        ObservationBlock second = scenario.Block(predecessors: new Predecessor(first, LagMinutes: 30));
        await PlanScenario.StoreAsync(factory, cancellationToken, second);
        using HttpClient planner = factory.CreateAuthenticatedClient();
        using HttpClient telescopeOperator = factory.CreateAuthenticatedClient("operator", Roles.Operator);
        await planner.PublishDraftAsync(scenario, cancellationToken);
        PlanResponse plan = await ReadPlanAsync(planner, scenario, cancellationToken);
        Dictionary<int, int> assignmentIds = plan.Assignments.ToDictionary(a => a.ObId, a => a.AssignmentId);
        this.time.SetUtcNow(PlanScenario.Dusk);
        await ChangeAsync(telescopeOperator, assignmentIds[first.Id], "start", cancellationToken);
        this.time.Advance(TimeSpan.FromMinutes(60));
        await ChangeAsync(telescopeOperator, assignmentIds[first.Id], predecessorEnd, cancellationToken);
        this.time.Advance(TimeSpan.FromMinutes(minutesAfterEnd));

        //Act
        using HttpResponseMessage response = await PostAsync(telescopeOperator, assignmentIds[second.Id], "start", cancellationToken);
        ObservationBlock stored = await factory.LoadBlockAsync(second.Id, cancellationToken);
        string? code = await response.ReadCodeAsync(cancellationToken);

        //Assert
        bool allowed = expectedStatus == HttpStatusCode.OK;
        await Assert.That(response.StatusCode).IsEqualTo(expectedStatus);
        await Assert.That(code).IsEqualTo(allowed ? null : ErrorCodes.ObPredecessorIncomplete);
        await Assert.That(stored.Status).IsEqualTo(allowed ? ObservationBlockStatus.InProgress : ObservationBlockStatus.Scheduled);
    }

    [Test]
    public async Task Complete_ChargesQuotaOnce_WhenSentConcurrently(CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await StartApiAsync();
        PlanScenario scenario = await PlanScenario.CreateAsync(factory, cancellationToken);
        await PlanScenario.StoreAsync(factory, cancellationToken, scenario.Block(), scenario.Block());
        using HttpClient planner = factory.CreateAuthenticatedClient();
        using HttpClient telescopeOperator = factory.CreateAuthenticatedClient("operator", Roles.Operator);
        await planner.PublishDraftAsync(scenario, cancellationToken);
        int assignmentId = (await ReadPlanAsync(planner, scenario, cancellationToken)).Assignments[0].AssignmentId;
        this.time.SetUtcNow(PlanScenario.Dusk);
        await ChangeAsync(telescopeOperator, assignmentId, "start", cancellationToken);

        //Act
        IEnumerable<Task<HttpResponseMessage>> requests = Enumerable.Range(0, 4).Select(
            _ => PostAsync(telescopeOperator, assignmentId, "complete", cancellationToken)
        );
        HttpResponseMessage[] responses = await Task.WhenAll(requests);
        (int Used, int Reserved) quota = await ReadQuotaAsync(factory, scenario, cancellationToken);
        int completed = responses.Count(r => r.StatusCode == HttpStatusCode.OK);
        int rejected = responses.Count(r => r.StatusCode == HttpStatusCode.Conflict);

        //Assert
        await Assert.That(completed).IsEqualTo(1);
        await Assert.That(rejected).IsEqualTo(3);
        await Assert.That(quota).IsEqualTo((60, 60));
    }

    [Test]
    [Arguments(Roles.Operator, HttpStatusCode.NotFound)]
    [Arguments(Roles.Planner, HttpStatusCode.Forbidden)]
    [Arguments(Roles.PrincipalInvestigator, HttpStatusCode.Forbidden)]
    [Arguments(Roles.Analyst, HttpStatusCode.Forbidden)]
    public async Task Transitions_AreOnlyForOperator(string role, HttpStatusCode expectedStatus, CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await StartApiAsync();
        using HttpClient client = factory.CreateAuthenticatedClient("user", role);

        //Act
        using HttpResponseMessage start = await PostAsync(client, int.MaxValue, "start", cancellationToken);
        using HttpResponseMessage complete = await PostAsync(client, int.MaxValue, "complete", cancellationToken);
        using HttpResponseMessage fail = await PostAsync(client, int.MaxValue, "fail", cancellationToken);

        //Assert
        await Assert.That(start.StatusCode).IsEqualTo(expectedStatus);
        await Assert.That(complete.StatusCode).IsEqualTo(expectedStatus);
        await Assert.That(fail.StatusCode).IsEqualTo(expectedStatus);
    }
    #endregion
}