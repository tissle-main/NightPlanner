using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Time.Testing;
using NightPlanner.Api.Features.MaintenanceWindows;
using NightPlanner.Api.Features.MaintenanceWindows.Create;
using NightPlanner.Api.Features.Plans;
using NightPlanner.Api.Features.Plans.Replan;
using NightPlanner.Api.Features.Plans.Versions;
using NightPlanner.Api.Features.TargetsOfOpportunity;
using NightPlanner.Api.Features.Telescopes;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Api.IntegrationTests.Plans;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.ObservationBlocks;

namespace NightPlanner.Api.IntegrationTests.MaintenanceWindows;

[ClassDataSource<ApiFactory>(Shared = SharedType.PerTestSession)]
public sealed class MaintenanceWindowsTests(ApiFactory thisFactory)
{
    #region Static
    private static async Task<PlanResponse> ReadPlanAsync(HttpClient client, PlanScenario scenario, CancellationToken cancellationToken)
    {
        return (await client.GetFromJsonAsync<PlanResponse>(new Uri(scenario.PublishedPlanPath, UriKind.Relative), cancellationToken))!;
    }
    private static async Task<List<MaintenanceWindowResponse>> ListAsync(HttpClient client, int telescopeId, CancellationToken cancellationToken)
    {
        return (await client.GetFromJsonAsync<List<MaintenanceWindowResponse>>(MaintenanceRequests.PathOf(telescopeId), cancellationToken))!;
    }
    private static Task<HttpResponseMessage> StartAsync(HttpClient client, int assignmentId, CancellationToken cancellationToken)
    {
        Uri uri = new(FormattableString.Invariant($"/api/assignments/{assignmentId}/start"), UriKind.Relative);
        return client.PostAsync(uri, content: null, cancellationToken);
    }
    private static string Describe(PlanResponse plan)
    {
        IEnumerable<string> assignments = plan.Assignments.OrderBy(a => a.Start).Select(
            a => FormattableString.Invariant($"{a.ObId}@{(a.Start - PlanScenario.Dusk).TotalMinutes}")
        );
        return string.Join(' ', assignments);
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
    public async Task Create_RemovesAffectedAssignmentsAndPlacesThemAgain(CancellationToken cancellationToken)
    {
        //Arrange: 22:00-23:00 and 23:00-24:00 are planned, a shorter block waits.
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock removed = scenario.Block();
        ObservationBlock kept = scenario.Block();
        ObservationBlock waiting = scenario.Block(durationMinutes: 30);
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, removed, kept);
        using HttpClient planner = thisFactory.CreateAuthenticatedClient();
        using HttpClient telescopeOperator = thisFactory.CreateAuthenticatedClient("operator-15", Roles.Operator);
        Guid planId = await planner.PublishDraftAsync(scenario, cancellationToken);
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, waiting);

        //Act: the window touches the second assignment, but does not overlap it.
        CreatedMaintenanceWindowResponse created = await telescopeOperator.CreateMaintenanceAsync(scenario, start: 30, end: 60, cancellationToken);
        ReplannedNightResponse night = created.Nights.Single();
        PlanResponse plan = await ReadPlanAsync(planner, scenario, cancellationToken);
        PlanVersionResponse version = await planner.LatestVersionAsync(planId, cancellationToken);
        ObservationBlock replanned = await thisFactory.LoadBlockAsync(removed.Id, cancellationToken);
        List<MaintenanceWindowResponse> windows = await ListAsync(planner, scenario.TelescopeId, cancellationToken);

        //Assert
        await Assert.That(night.Removed.Select(r => $"{r.ObId} {r.Rule}")).IsEquivalentTo([$"{removed.Id} I13"]);
        await Assert.That(night.Unchanged).IsEqualTo(1);
        await Assert.That(Describe(plan)).IsEqualTo($"{waiting.Id}@0 {kept.Id}@60 {removed.Id}@120");
        await Assert.That((version.Number, version.Cause, version.Author)).IsEqualTo((2, "Maintenance", "operator-15"));
        await Assert.That((replanned.Status, replanned.LastReturnReason)).IsEqualTo((ObservationBlockStatus.Scheduled, ReturnReason.Maintenance));
        await Assert.That(await scenario.ReservedMinutesAsync(thisFactory, cancellationToken)).IsEqualTo(150);
        await Assert.That(windows).IsEquivalentTo([created.Window]);
    }

    [Test]
    public async Task Create_ReturnsBlockToPendingAndReleasesQuota_WhenNothingFits(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock block = scenario.Block(durationMinutes: 180);
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, block);
        using HttpClient planner = thisFactory.CreateAuthenticatedClient();
        using HttpClient telescopeOperator = thisFactory.CreateAuthenticatedClient(role: Roles.Operator);
        Guid planId = await planner.PublishDraftAsync(scenario, cancellationToken);

        //Act
        await telescopeOperator.CreateMaintenanceAsync(scenario, start: 100, end: 110, cancellationToken);
        ObservationBlock returned = await thisFactory.LoadBlockAsync(block.Id, cancellationToken);
        PlanResponse plan = await ReadPlanAsync(planner, scenario, cancellationToken);
        using HttpResponseMessage rollback = await planner.RollBackAsync(planId, number: 1, cancellationToken);

        //Assert
        await Assert.That((returned.Status, returned.LastReturnReason)).IsEqualTo((ObservationBlockStatus.Pending, ReturnReason.Maintenance));
        await Assert.That(plan.Assignments).IsEmpty();
        await Assert.That(await scenario.ReservedMinutesAsync(thisFactory, cancellationToken)).IsEqualTo(0);
        await Assert.That(rollback.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(await rollback.ReadViolationsAsync(cancellationToken)).IsEqualTo($"I13:{block.Id}");
    }

    [Test]
    public async Task Create_ReturnsConflictAndChangesNothing_WhenObservationIsRunning(CancellationToken cancellationToken)
    {
        //Arrange: the first block runs, the second one is planned after it.
        await using ApiFactory factory = await StartApiAsync();
        PlanScenario scenario = await PlanScenario.CreateAsync(factory, cancellationToken);
        await PlanScenario.StoreAsync(factory, cancellationToken, scenario.Block(), scenario.Block());
        using HttpClient planner = factory.CreateAuthenticatedClient();
        using HttpClient telescopeOperator = factory.CreateAuthenticatedClient(role: Roles.Operator);
        await planner.PublishDraftAsync(scenario, cancellationToken);
        PlanResponse before = await ReadPlanAsync(planner, scenario, cancellationToken);
        this.time.SetUtcNow(PlanScenario.Dusk);
        using HttpResponseMessage started = await StartAsync(
            client: telescopeOperator,
            assignmentId: before.Assignments.MinBy(a => a.Start)!.AssignmentId,
            cancellationToken: cancellationToken
        );

        //Act
        using HttpResponseMessage response = await telescopeOperator.SubmitMaintenanceAsync(
            telescopeId: scenario.TelescopeId,
            start: 30,
            end: 90,
            cancellationToken: cancellationToken
        );
        PlanResponse after = await ReadPlanAsync(planner, scenario, cancellationToken);
        List<MaintenanceWindowResponse> windows = await ListAsync(planner, scenario.TelescopeId, cancellationToken);
        using HttpResponseMessage later = await telescopeOperator.SubmitMaintenanceAsync(scenario.TelescopeId, start: 60, end: 90, cancellationToken);

        //Assert
        await Assert.That(started.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(await response.ReadCodeAsync(cancellationToken)).IsEqualTo(ErrorCodes.MaintenanceObservationRunning);
        await Assert.That((after.Version, Describe(after))).IsEqualTo((before.Version, Describe(before)));
        await Assert.That(windows).IsEmpty();
        await Assert.That(later.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    [Test]
    public async Task Create_ReturnsConflict_WhenObservationOutlastsItsNight(CancellationToken cancellationToken)
    {
        //Arrange: the block starts 10 minutes before the end of the night, and the window begins after it.
        await using ApiFactory factory = await StartApiAsync();
        PlanScenario scenario = await PlanScenario.CreateAsync(factory, cancellationToken);
        await PlanScenario.StoreAsync(factory, cancellationToken, scenario.Block());
        using HttpClient planner = factory.CreateAuthenticatedClient();
        using HttpClient telescopeOperator = factory.CreateAuthenticatedClient(role: Roles.Operator);
        await planner.PublishDraftAsync(scenario, cancellationToken);
        int assignmentId = (await ReadPlanAsync(planner, scenario, cancellationToken)).Assignments.Single().AssignmentId;
        this.time.SetUtcNow(PlanScenario.Dusk.AddMinutes(230));
        using HttpResponseMessage started = await StartAsync(telescopeOperator, assignmentId, cancellationToken);

        //Act
        using HttpResponseMessage response = await telescopeOperator.SubmitMaintenanceAsync(
            telescopeId: scenario.TelescopeId,
            start: 250,
            end: 300,
            cancellationToken: cancellationToken
        );
        using HttpResponseMessage later = await telescopeOperator.SubmitMaintenanceAsync(
            telescopeId: scenario.TelescopeId,
            start: 290,
            end: 300,
            cancellationToken: cancellationToken
        );

        //Assert
        await Assert.That(started.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(await response.ReadCodeAsync(cancellationToken)).IsEqualTo(ErrorCodes.MaintenanceObservationRunning);
        await Assert.That(later.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    [Test]
    public async Task Start_ReturnsConflict_WhenLateBlockMeetsMaintenance(CancellationToken cancellationToken)
    {
        //Arrange: the block should have started 10 minutes ago, so replanning does not move it.
        await using ApiFactory factory = await StartApiAsync();
        PlanScenario scenario = await PlanScenario.CreateAsync(factory, cancellationToken);
        await PlanScenario.StoreAsync(factory, cancellationToken, scenario.Block());
        using HttpClient planner = factory.CreateAuthenticatedClient();
        using HttpClient telescopeOperator = factory.CreateAuthenticatedClient(role: Roles.Operator);
        await planner.PublishDraftAsync(scenario, cancellationToken);
        int assignmentId = (await ReadPlanAsync(planner, scenario, cancellationToken)).Assignments.Single().AssignmentId;
        this.time.SetUtcNow(PlanScenario.Dusk.AddMinutes(10));
        await telescopeOperator.CreateMaintenanceAsync(scenario, start: 30, end: 40, cancellationToken);

        //Act
        using HttpResponseMessage response = await StartAsync(telescopeOperator, assignmentId, cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(await response.ReadCodeAsync(cancellationToken)).IsEqualTo(ErrorCodes.TelescopeInMaintenance);
    }

    [Test]
    [Repeat(4)]
    [Arguments(0, 30)]
    [Arguments(230, 250)]
    public async Task Create_NeverMeetsRunningObservation_WhenStartedAtTheSameTime(int now, int windowStart, CancellationToken cancellationToken)
    {
        //Arrange: in the second case the window begins after the end of the night.
        await using ApiFactory factory = await StartApiAsync();
        PlanScenario scenario = await PlanScenario.CreateAsync(factory, cancellationToken);
        ObservationBlock block = scenario.Block();
        await PlanScenario.StoreAsync(factory, cancellationToken, block);
        using HttpClient planner = factory.CreateAuthenticatedClient();
        using HttpClient telescopeOperator = factory.CreateAuthenticatedClient(role: Roles.Operator);
        await planner.PublishDraftAsync(scenario, cancellationToken);
        int assignmentId = (await ReadPlanAsync(planner, scenario, cancellationToken)).Assignments.Single().AssignmentId;
        this.time.SetUtcNow(PlanScenario.Dusk.AddMinutes(now));

        //Act
        HttpResponseMessage[] responses = await Task.WhenAll(
            StartAsync(telescopeOperator, assignmentId, cancellationToken),
            telescopeOperator.SubmitMaintenanceAsync(scenario.TelescopeId, windowStart, windowStart + 10, cancellationToken)
        );
        bool isRunning = (await factory.LoadBlockAsync(block.Id, cancellationToken)).Status == ObservationBlockStatus.InProgress;
        int windows = (await ListAsync(planner, scenario.TelescopeId, cancellationToken)).Count;

        //Assert: exactly one of the two requests succeeds.
        await Assert.That(responses.Count(r => r.IsSuccessStatusCode)).IsEqualTo(1);
        await Assert.That(windows).IsEqualTo(isRunning ? 0 : 1);
    }

    [Test]
    public async Task Maintenance_IsRespectedByDraftsManualChangesAndTargetsOfOpportunity(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock block = scenario.Block();
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, block);
        using HttpClient planner = thisFactory.CreateAuthenticatedClient();
        using HttpClient telescopeOperator = thisFactory.CreateAuthenticatedClient(role: Roles.Operator);
        await telescopeOperator.CreateMaintenanceAsync(scenario, start: -600, end: 60, cancellationToken);

        //Act
        Guid planId = await planner.PublishDraftAsync(scenario, cancellationToken);
        PlanResponse plan = await ReadPlanAsync(planner, scenario, cancellationToken);
        object move = new
        {
            move = new[] { new { obId = block.Id, start = PlanScenario.Dusk.AddMinutes(59) } },
        };
        using HttpResponseMessage moved = await planner.ChangeAsync(planId, move, cancellationToken);
        TooResponse too = await scenario.CreateTooAsync(planner, windowStart: 0, deadline: 240, cancellationToken);

        //Assert
        await Assert.That(Describe(plan)).IsEqualTo($"{block.Id}@60");
        await Assert.That(moved.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(await moved.ReadViolationsAsync(cancellationToken)).IsEqualTo($"I13:{block.Id}");
        await Assert.That(too.Start).IsGreaterThanOrEqualTo(PlanScenario.Dusk.AddMinutes(60));
    }

    [Test]
    public async Task Create_RejectsInvalidWindows(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        using HttpClient client = thisFactory.CreateAuthenticatedClient(role: Roles.Operator);
        DateTimeOffset past = new(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);
        CreateMaintenanceWindowRequest ended = new(past, past.AddHours(1));

        //Act
        using HttpResponseMessage inPast = await client.PostAsJsonAsync(MaintenanceRequests.PathOf(scenario.TelescopeId), ended, cancellationToken);
        using HttpResponseMessage reversed = await client.SubmitMaintenanceAsync(scenario.TelescopeId, start: 60, end: 30, cancellationToken);
        using HttpResponseMessage tooLong = await client.SubmitMaintenanceAsync(scenario.TelescopeId, start: 0, end: 60 * 24 * 32, cancellationToken);
        using HttpResponseMessage empty = await client.PostAsJsonAsync(MaintenanceRequests.PathOf(scenario.TelescopeId), new { }, cancellationToken);
        using HttpResponseMessage unknown = await client.SubmitMaintenanceAsync(int.MaxValue, start: 0, end: 60, cancellationToken);

        //Assert
        await Assert.That(inPast.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(await inPast.ReadCodeAsync(cancellationToken)).IsEqualTo(ErrorCodes.MaintenanceInPast);
        await Assert.That(reversed.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(await tooLong.ReadCodeAsync(cancellationToken)).IsEqualTo(ErrorCodes.MaintenanceTooLong);
        await Assert.That(empty.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(unknown.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(await unknown.ReadCodeAsync(cancellationToken)).IsEqualTo(TelescopesEndpoints.TelescopeNotFoundCode);
    }

    [Test]
    [Arguments(Roles.Planner)]
    [Arguments(Roles.PrincipalInvestigator)]
    [Arguments(Roles.Analyst)]
    public async Task Create_IsForbidden_ForOtherRoles(string role, CancellationToken cancellationToken)
    {
        //Arrange
        using HttpClient client = thisFactory.CreateAuthenticatedClient("user", role);

        //Act
        using HttpResponseMessage response = await client.SubmitMaintenanceAsync(int.MaxValue, start: 0, end: 60, cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(await response.ReadCodeAsync(cancellationToken)).IsEqualTo(ErrorHandling.ForbiddenCode);
    }
    #endregion
}