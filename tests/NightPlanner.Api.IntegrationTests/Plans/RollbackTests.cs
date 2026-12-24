using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NightPlanner.Api.Features.Plans;
using NightPlanner.Api.Features.Plans.Versions;
using NightPlanner.Api.Features.TargetsOfOpportunity;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Paging;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Api.IntegrationTests.ObservationBlocks;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Programs;

namespace NightPlanner.Api.IntegrationTests.Plans;

[ClassDataSource<ApiFactory>(Shared = SharedType.PerTestSession)]
public sealed class RollbackTests(ApiFactory thisFactory)
{
    #region Static
    private static object Removal(params int[] blockIds)
    {
        return new { remove = blockIds };
    }
    private static object Addition(PlanScenario scenario, ObservationBlock block, int minute)
    {
        return new
        {
            add = new[] { new { obId = block.Id, scenario.TelescopeId, scenario.InstrumentId, start = PlanScenario.Dusk.AddMinutes(minute) } },
        };
    }
    private static async Task ChangeAsync(HttpClient client, Guid planId, object changes, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await client.ChangeAsync(planId, changes, cancellationToken);
        response.EnsureSuccessStatusCode();
    }
    #endregion

    #region Instance
    private async Task UpdateAsync(Func<AppDbContext, Task> update, CancellationToken cancellationToken)
    {
        //Changes the state directly, where the API cannot do it yet.
        await using AsyncServiceScope scope = thisFactory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await update(db);
        await db.SaveChangesAsync(cancellationToken);
    }
    private Task StartAsync(ObservationBlock block, bool completed, CancellationToken cancellationToken)
    {
        return UpdateAsync(async db =>
        {
            ObservationBlock stored = await db.ObservationBlocks.SingleAsync(o => o.Id == block.Id, cancellationToken);
            ScienceProgram program = await db.Programs.SingleAsync(p => p.Id == block.ProgramId, cancellationToken);
            stored.Start(PlanScenario.Dusk);
            if(completed)
            {
                stored.Complete(program, PlanScenario.Dusk.AddHours(1));
            }
        }, cancellationToken);
    }

    [Test]
    public async Task Rollback_RestoresAssignmentsAndQuota(CancellationToken cancellationToken)
    {
        //Arrange: version 1 is 22:00 kept, 23:00 moved, 00:00 removed; version 2 also has a new block.
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock kept = scenario.Block();
        ObservationBlock moved = scenario.Block();
        ObservationBlock removed = scenario.Block();
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, kept, moved, removed);
        using HttpClient client = thisFactory.CreateAuthenticatedClient("planner-2");
        Guid planId = await client.PublishDraftAsync(scenario, cancellationToken);
        ObservationBlock added = scenario.Block(durationMinutes: 30);
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, added);
        await ChangeAsync(client, planId, Removal(removed.Id), cancellationToken);
        await ChangeAsync(
            client: client,
            planId: planId,
            changes: new { move = new[] { new { obId = moved.Id, start = PlanScenario.Dusk.AddMinutes(90) } } },
            cancellationToken: cancellationToken
        );
        await ChangeAsync(client, planId, Addition(scenario, added, minute: 150), cancellationToken);

        //Act
        using HttpResponseMessage response = await client.RollBackAsync(planId, number: 1, cancellationToken);
        PlanResponse? plan = await response.Content.ReadFromJsonAsync<PlanResponse>(cancellationToken);
        PlanVersionResponse version = await client.LatestVersionAsync(planId, cancellationToken);
        PlanDiffResponse? difference = await client.GetFromJsonAsync<PlanDiffResponse>($"/api/plans/{planId}/versions/1/diff/5", cancellationToken);
        bool isCurrent = await client.IsLatestVersionCurrentAsync(scenario, planId, cancellationToken);
        ObservationBlock storedAdded = await thisFactory.LoadBlockAsync(added.Id, cancellationToken);
        ObservationBlock storedRemoved = await thisFactory.LoadBlockAsync(removed.Id, cancellationToken);
        int reserved = await scenario.ReservedMinutesAsync(thisFactory, cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(plan!.Version).IsEqualTo(5);
        await Assert.That(version.Describe()).IsEqualTo($"5 Rollback planner-2: +{removed.Id}@00:00 -{added.Id}@00:30 ~{moved.Id}@23:30>23:00 =1");
        await Assert.That(version.RestoredVersion).IsEqualTo(1);
        await Assert.That(difference!.Describe()).IsEqualTo("=3");
        await Assert.That(isCurrent).IsTrue();
        await Assert.That((storedAdded.Status, storedAdded.LastReturnReason)).IsEqualTo((ObservationBlockStatus.Pending, ReturnReason.RolledBack));
        await Assert.That(storedRemoved.Status).IsEqualTo(ObservationBlockStatus.Scheduled);
        await Assert.That(reserved).IsEqualTo(180);
    }

    [Test]
    public async Task Rollback_ReturnsViolationsAndChangesNothing_WhenBlockWasWithdrawn(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock withdrawn = scenario.Block();
        ObservationBlock removed = scenario.Block();
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, withdrawn, removed);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        using HttpClient owner = thisFactory.CreateAuthenticatedClient(scenario.Owner, Roles.PrincipalInvestigator);
        Guid planId = await client.PublishDraftAsync(scenario, cancellationToken);
        await ChangeAsync(client, planId, Removal(removed.Id), cancellationToken);
        using HttpResponseMessage withdrawal = await owner.WithdrawAsync(withdrawn.Id, cancellationToken);

        //Act
        using HttpResponseMessage response = await client.RollBackAsync(planId, number: 1, cancellationToken);
        string? code = await response.ReadCodeAsync(cancellationToken);
        string violations = await response.ReadViolationsAsync(cancellationToken);
        PageResponse<PlanVersionResponse> versions = await client.ListVersionsAsync(planId, cancellationToken);
        ObservationBlock stored = await thisFactory.LoadBlockAsync(removed.Id, cancellationToken);
        int reserved = await scenario.ReservedMinutesAsync(thisFactory, cancellationToken);

        //Assert
        await Assert.That(withdrawal.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(code).IsEqualTo(ProblemResults.PlanConflictCode);
        await Assert.That(violations).IsEqualTo($"I10:{withdrawn.Id}");
        await Assert.That(versions.Total).IsEqualTo(3);
        await Assert.That(stored.Status).IsEqualTo(ObservationBlockStatus.Pending);
        await Assert.That(reserved).IsEqualTo(0);
    }

    [Test]
    public async Task Rollback_ReturnsViolations_WhenForecastGotWorseOrQuotaIsSpent(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock block = scenario.Block();
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, block);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        Guid planId = await client.PublishDraftAsync(scenario, cancellationToken);
        await ChangeAsync(client, planId, Removal(block.Id), cancellationToken);
        await UpdateAsync(async db =>
        {
            ScienceProgram program = await db.Programs.SingleAsync(p => p.Id == scenario.ProgramId, cancellationToken);
            program.Reserve(PlanScenario.AllocatedMinutes - 59);
        }, cancellationToken);

        //Act
        using HttpResponseMessage withoutQuota = await client.RollBackAsync(planId, number: 1, cancellationToken);
        string quotaViolations = await withoutQuota.ReadViolationsAsync(cancellationToken);
        await UpdateAsync(async db =>
        {
            ScienceProgram program = await db.Programs.SingleAsync(p => p.Id == scenario.ProgramId, cancellationToken);
            program.Release(PlanScenario.AllocatedMinutes - 59);
            await db.WeatherForecastHours.Where(h => h.SiteId == scenario.SiteId).ExecuteDeleteAsync(cancellationToken);
        }, cancellationToken);
        using HttpResponseMessage withoutForecast = await client.RollBackAsync(planId, number: 1, cancellationToken);
        string weatherViolations = await withoutForecast.ReadViolationsAsync(cancellationToken);

        //Assert
        await Assert.That(quotaViolations).IsEqualTo($"I9:{block.Id}");
        await Assert.That(weatherViolations).IsEqualTo($"I4:{block.Id}");
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Rollback_KeepsStartedAndCompletedBlocks(bool completed, CancellationToken cancellationToken)
    {
        //Arrange: the executed block came after version 1.
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock removed = scenario.Block();
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, removed);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        Guid planId = await client.PublishDraftAsync(scenario, cancellationToken);
        ObservationBlock executed = scenario.Block(durationMinutes: 30);
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, executed);
        await ChangeAsync(client, planId, Removal(removed.Id), cancellationToken);
        await ChangeAsync(client, planId, Addition(scenario, executed, minute: 60), cancellationToken);
        await StartAsync(executed, completed, cancellationToken);

        //Act
        using HttpResponseMessage response = await client.RollBackAsync(planId, number: 1, cancellationToken);
        PlanVersionResponse version = await client.LatestVersionAsync(planId, cancellationToken);
        ObservationBlock stored = await thisFactory.LoadBlockAsync(executed.Id, cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(version.Describe()).IsEqualTo($"4 Rollback test-user: +{removed.Id}@22:00 =1");
        await Assert.That(stored.IsExecuted).IsTrue();
    }

    [Test]
    public async Task Rollback_KeepsScheduledBlocks_WhenTheirStartHasPassed(CancellationToken cancellationToken)
    {
        //Arrange: the night began over an hour ago. After version 1 a block was moved into the past hour, one was added there, one was removed.
        DateTimeOffset now = DateTimeOffset.UtcNow;
        DateTimeOffset dusk = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, 0, 0, TimeSpan.Zero).AddHours(-1);
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken, dusk);
        ObservationBlock moved = scenario.Block(durationMinutes: 30);
        ObservationBlock added = scenario.Block(durationMinutes: 30);
        ObservationBlock removed = scenario.Block(durationMinutes: 30);
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, moved, added, removed);
        NightPlan plan = new(scenario.NightId, dusk);
        await UpdateAsync(async db =>
        {
            ScienceProgram program = await db.Programs.SingleAsync(p => p.Id == scenario.ProgramId, cancellationToken);
            int[] scheduledIds = [moved.Id, added.Id];
            List<ObservationBlock> scheduled = await db.ObservationBlocks.Where(o => scheduledIds.Contains(o.Id)).ToListAsync(cancellationToken);
            scheduled.ForEach(o => o.Schedule(program));
            Assign(moved, minute: 120);
            Assign(removed, minute: 180);
            db.NightPlans.Add(plan);
            db.PlanVersions.Add(plan.Publish(dusk));
            IReadOnlyList<PlanVersionAssignment> before = plan.CopyAssignments();
            plan.Move(moved.Id, scenario.TelescopeId, scenario.InstrumentId, dusk, dusk.AddMinutes(30));
            Assign(added, minute: 30);
            plan.Unassign(removed.Id);
            db.PlanVersions.Add(plan.RecordChange(before, PlanVersionCause.ManualChange, "planner", dusk)!);
        }, cancellationToken);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();

        //Act
        using HttpResponseMessage response = await client.RollBackAsync(plan.Id, number: 1, cancellationToken);
        PlanVersionResponse version = await client.LatestVersionAsync(plan.Id, cancellationToken);
        ObservationBlock stored = await thisFactory.LoadBlockAsync(added.Id, cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(version.Changes.Added.Single().ObId).IsEqualTo(removed.Id);
        await Assert.That(version.Changes.Removed.Count + version.Changes.Moved.Count).IsEqualTo(0);
        await Assert.That(version.Changes.Unchanged).IsEqualTo(2);
        await Assert.That(stored.Status).IsEqualTo(ObservationBlockStatus.Scheduled);

        void Assign(ObservationBlock block, int minute)
        {
            DateTimeOffset start = dusk.AddMinutes(minute);
            plan.Assign(block.Id, scenario.TelescopeId, scenario.InstrumentId, start, start.AddMinutes(30));
        }
    }

    [Test]
    public async Task Rollback_ReturnsViolation_WhenSlewTakesLongerNow(CancellationToken cancellationToken)
    {
        //Arrange: version 1 leaves exactly the 5 minutes that the telescope needs to turn to the second target.
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        PlanScenario distant = scenario with
        {
            TargetId = await PlanScenario.AddDistantTargetAsync(thisFactory, scenario, cancellationToken),
        };
        ObservationBlock kept = scenario.Block();
        ObservationBlock removed = distant.Block();
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, kept, removed);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        Guid planId = await client.PublishDraftAsync(scenario, cancellationToken);
        await ChangeAsync(client, planId, Removal(removed.Id), cancellationToken);
        await UpdateAsync(
            update: db => db.Telescopes.Where(t => t.Id == scenario.TelescopeId).ExecuteUpdateAsync(
                setPropertyCalls: s => s.SetProperty(t => t.SettleMinutes, 3),
                cancellationToken: cancellationToken
            ),
            cancellationToken: cancellationToken
        );

        //Act
        using HttpResponseMessage response = await client.RollBackAsync(planId, number: 1, cancellationToken);
        string violations = await response.ReadViolationsAsync(cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(violations).IsEqualTo($"I12:{removed.Id}");
    }

    [Test]
    public async Task Rollback_RemovesTargetOfOpportunity(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock displaced = scenario.Block();
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, displaced);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        Guid planId = await client.PublishDraftAsync(scenario, cancellationToken);
        TooResponse too = await scenario.CreateTooAsync(client, windowStart: 0, deadline: 60, cancellationToken);

        //Act
        using HttpResponseMessage without = await client.RollBackAsync(planId, number: 1, cancellationToken);
        PlanVersionResponse removal = await client.LatestVersionAsync(planId, cancellationToken);
        ObservationBlock stored = await thisFactory.LoadBlockAsync(too.ObId, cancellationToken);
        using HttpResponseMessage with = await client.RollBackAsync(planId, number: 2, cancellationToken);
        PlanVersionResponse restoration = await client.LatestVersionAsync(planId, cancellationToken);

        //Assert
        await Assert.That(without.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(removal.Describe()).IsEqualTo($"3 Rollback test-user: -{too.ObId}@22:00 ~{displaced.Id}@23:00>22:00 =0");
        await Assert.That((stored.Status, stored.LastReturnReason)).IsEqualTo((ObservationBlockStatus.Pending, ReturnReason.RolledBack));
        await Assert.That(with.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(restoration.Describe()).IsEqualTo($"4 Rollback test-user: +{too.ObId}@22:00 ~{displaced.Id}@22:00>23:00 =0");
    }

    [Test]
    [Repeat(4)]
    public async Task Rollback_LosesNothing_WhenManualChangesRunAtTheSameTime(CancellationToken cancellationToken)
    {
        //Arrange: whatever the order is, every version has to follow from the one before it.
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock first = scenario.Block();
        ObservationBlock second = scenario.Block(durationMinutes: 30);
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, first);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        Guid planId = await client.PublishDraftAsync(scenario, cancellationToken);
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, second);

        //Act
        Task<HttpResponseMessage>[] requests =
        [
            client.RollBackAsync(planId, number: 1, cancellationToken),
            client.ChangeAsync(planId, Addition(scenario, second, minute: 60), cancellationToken),
            client.RollBackAsync(planId, number: 1, cancellationToken),
        ];
        HttpResponseMessage[] responses = await Task.WhenAll(requests);
        PageResponse<PlanVersionResponse> versions = await client.ListVersionsAsync(planId, cancellationToken);
        bool isCurrent = await client.IsLatestVersionCurrentAsync(scenario, planId, cancellationToken);
        PlanResponse? plan = await client.GetFromJsonAsync<PlanResponse>(new Uri(scenario.PublishedPlanPath, UriKind.Relative), cancellationToken);
        int reserved = await scenario.ReservedMinutesAsync(thisFactory, cancellationToken);

        //Assert
        await Assert.That(responses.All(r => r.StatusCode == HttpStatusCode.OK)).IsTrue();
        await Assert.That(versions.Items.Select(v => v.Number).SequenceEqual([4, 3, 2, 1])).IsTrue();
        await Assert.That(isCurrent).IsTrue();
        await Assert.That(reserved).IsEqualTo(plan!.Assignments.Count == 2 ? 90 : 60);
    }

    [Test]
    public async Task Rollback_RequiresPlannerAndKnownVersion(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        using HttpClient analyst = thisFactory.CreateAuthenticatedClient(role: Roles.Analyst);
        Guid planId = await client.PublishDraftAsync(scenario, cancellationToken);

        //Act
        using HttpResponseMessage forbidden = await analyst.RollBackAsync(planId, number: 1, cancellationToken);
        using HttpResponseMessage unknown = await client.RollBackAsync(planId, number: 2, cancellationToken);
        string? code = await unknown.ReadCodeAsync(cancellationToken);

        //Assert
        await Assert.That(forbidden.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(unknown.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(code).IsEqualTo(PlanCodes.VersionNotFound);
    }
    #endregion
}