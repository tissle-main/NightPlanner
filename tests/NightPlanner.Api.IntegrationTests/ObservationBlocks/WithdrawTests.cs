using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NightPlanner.Api.Features.ObservationBlocks;
using NightPlanner.Api.Features.ObservationBlocks.Submit;
using NightPlanner.Api.Features.ObservationBlocks.Withdraw;
using NightPlanner.Api.Features.Plans;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Paging;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Api.IntegrationTests.Plans;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Programs;

namespace NightPlanner.Api.IntegrationTests.ObservationBlocks;

[ClassDataSource<ApiFactory>(Shared = SharedType.PerTestSession)]
public sealed class WithdrawTests(ApiFactory thisFactory)
{
    #region Static
    private static async Task<WithdrawalResponse> ReadAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        response.EnsureSuccessStatusCode();
        WithdrawalResponse? withdrawal = await response.Content.ReadFromJsonAsync<WithdrawalResponse>(cancellationToken);
        return withdrawal ?? throw new InvalidOperationException("The withdrawal is empty.");
    }
    private static async Task<PlanResponse> PublishAsync(PlanScenario scenario, HttpClient planner, CancellationToken cancellationToken)
    {
        PlanResponse draft = await scenario.BuildDraftAsync(planner, cancellationToken);
        using HttpResponseMessage response = await planner.PublishAsync(draft.PlanId, idempotencyKey: null, cancellationToken);
        response.EnsureSuccessStatusCode();
        return draft;
    }
    private static async Task<PlanResponse?> FindPublishedAsync(PlanScenario scenario, HttpClient client, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await client.GetAsync(new Uri(scenario.PublishedPlanPath, UriKind.Relative), cancellationToken);
        return response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync<PlanResponse>(cancellationToken) : null;
    }
    #endregion

    #region Instance
    private HttpClient ClientFor(string owner)
    {
        return thisFactory.CreateAuthenticatedClient(owner, Roles.PrincipalInvestigator);
    }
    private async Task StorePublishedAsync(PlanScenario scenario, ObservationBlock block, CancellationToken cancellationToken)
    {
        //Stores the plan directly: the planner never schedules a block before its predecessor at another site is completed.
        await using AsyncServiceScope scope = thisFactory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        ScienceProgram program = await db.Programs.SingleAsync(p => p.Id == scenario.ProgramId, cancellationToken);
        block.Schedule(program);
        db.ObservationBlocks.Add(block);
        await db.SaveChangesAsync(cancellationToken);
        NightPlan plan = new(scenario.NightId, PlanScenario.Dusk.AddDays(-1));
        plan.Assign(block.Id, scenario.TelescopeId, scenario.InstrumentId, PlanScenario.Dusk, PlanScenario.Dusk.AddMinutes(block.DurationMinutes));
        plan.Publish(PlanScenario.Dusk.AddDays(-1));
        db.NightPlans.Add(plan);
        await db.SaveChangesAsync(cancellationToken);
    }
    private async Task<ObservationBlockStatus> StatusOfAsync(ObservationBlock block, CancellationToken cancellationToken)
    {
        return (await thisFactory.LoadBlockAsync(block.Id, cancellationToken)).Status;
    }

    [Test]
    public async Task Withdraw_CancelsDependentsOnceAndFreesPlan_ForSpecificationExample(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock first = scenario.Block(durationMinutes: 30);
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, first);
        ObservationBlock second = scenario.Block(durationMinutes: 30, predecessors: new Predecessor(first, LagMinutes: 0));
        ObservationBlock third = scenario.Block(durationMinutes: 30, predecessors: new Predecessor(first, LagMinutes: 0));
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, second, third);
        ObservationBlock fourth = scenario.Block(
            durationMinutes: 30,
            predecessors: [new Predecessor(second, LagMinutes: 0), new Predecessor(third, LagMinutes: 0)]
        );
        ObservationBlock fifth = scenario.Block(durationMinutes: 45);
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, fourth, fifth);
        using HttpClient planner = thisFactory.CreateAuthenticatedClient();
        using HttpClient owner = ClientFor(scenario.Owner);
        PlanResponse plan = await PublishAsync(scenario, planner, cancellationToken);
        PlanAssignmentResponse kept = plan.Assignments.Single(a => a.ObId == fifth.Id);

        //Act
        using HttpResponseMessage response = await owner.WithdrawAsync(first.Id, cancellationToken);
        WithdrawalResponse withdrawal = await ReadAsync(response, cancellationToken);
        PlanResponse? changed = await FindPublishedAsync(scenario, planner, cancellationToken);

        //Assert
        await Assert.That(plan.Assignments.Count).IsEqualTo(5);
        await Assert.That(withdrawal.ObId).IsEqualTo(first.Id);
        await Assert.That(withdrawal.Cancelled.SequenceEqual([second.Id, third.Id, fourth.Id])).IsTrue();
        await Assert.That(withdrawal.ReleasedMinutes.SequenceEqual([new ReleasedMinutesResponse(scenario.ProgramId, 120)])).IsTrue();
        await Assert.That(changed!.Assignments.SequenceEqual([kept])).IsTrue();
        await Assert.That(await StatusOfAsync(first, cancellationToken)).IsEqualTo(ObservationBlockStatus.Withdrawn);
        await Assert.That(await StatusOfAsync(fourth, cancellationToken)).IsEqualTo(ObservationBlockStatus.Cancelled);
        await Assert.That(await StatusOfAsync(fifth, cancellationToken)).IsEqualTo(ObservationBlockStatus.Scheduled);
        await Assert.That(await scenario.ReservedMinutesAsync(thisFactory, cancellationToken)).IsEqualTo(45);
    }

    [Test]
    public async Task Withdraw_FreesPlansOfSeveralSites(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario site = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        PlanScenario otherSite = await PlanScenario.CreateAsync(thisFactory, cancellationToken) with
        {
            ProgramId = site.ProgramId,
            Owner = site.Owner,
        };
        ObservationBlock first = site.Block();
        await StorePublishedAsync(site, first, cancellationToken);
        ObservationBlock second = otherSite.Block(durationMinutes: 30, predecessors: new Predecessor(first, LagMinutes: 0));
        await StorePublishedAsync(otherSite, second, cancellationToken);
        using HttpClient owner = ClientFor(site.Owner);

        //Act
        using HttpResponseMessage response = await owner.WithdrawAsync(first.Id, cancellationToken);
        WithdrawalResponse withdrawal = await ReadAsync(response, cancellationToken);
        PlanResponse? plan = await FindPublishedAsync(site, owner, cancellationToken);
        PlanResponse? otherPlan = await FindPublishedAsync(otherSite, owner, cancellationToken);

        //Assert
        await Assert.That(withdrawal.Cancelled.SequenceEqual([second.Id])).IsTrue();
        await Assert.That(withdrawal.ReleasedMinutes.Single().Minutes).IsEqualTo(90);
        await Assert.That(plan!.Assignments).IsEmpty();
        await Assert.That(otherPlan!.Assignments).IsEmpty();
        await Assert.That(await site.ReservedMinutesAsync(thisFactory, cancellationToken)).IsEqualTo(0);
    }

    [Test]
    public async Task Withdraw_ReleasesNothingForPendingBlock_AndCannotBeRepeated(CancellationToken cancellationToken)
    {
        //Arrange
        ProgramScenario scenario = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);
        int block = await scenario.StoreBlockAsync(thisFactory, withdrawn: false, cancellationToken);
        using HttpClient owner = ClientFor(scenario.Owner);

        //Act
        using HttpResponseMessage response = await owner.WithdrawAsync(block, cancellationToken);
        WithdrawalResponse withdrawal = await ReadAsync(response, cancellationToken);
        using HttpResponseMessage repeated = await owner.WithdrawAsync(block, cancellationToken);
        string? code = await repeated.ReadCodeAsync(cancellationToken);

        //Assert
        await Assert.That(withdrawal.Cancelled).IsEmpty();
        await Assert.That(withdrawal.ReleasedMinutes).IsEmpty();
        await Assert.That(repeated.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(code).IsEqualTo(ErrorCodes.ObInvalidTransition);
    }

    [Test]
    public async Task Withdraw_IsOnlyForOwnerOfKnownBlock(CancellationToken cancellationToken)
    {
        //Arrange
        ProgramScenario scenario = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);
        ProgramScenario other = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);
        int block = await scenario.StoreBlockAsync(thisFactory, withdrawn: false, cancellationToken);
        using HttpClient owner = ClientFor(scenario.Owner);
        using HttpClient stranger = ClientFor(other.Owner);
        using HttpClient planner = thisFactory.CreateAuthenticatedClient(scenario.Owner);

        //Act
        using HttpResponseMessage foreign = await stranger.WithdrawAsync(block, cancellationToken);
        using HttpResponseMessage otherRole = await planner.WithdrawAsync(block, cancellationToken);
        using HttpResponseMessage unknown = await owner.WithdrawAsync(int.MaxValue, cancellationToken);
        string? foreignCode = await foreign.ReadCodeAsync(cancellationToken);
        string? unknownCode = await unknown.ReadCodeAsync(cancellationToken);
        ObservationBlock untouched = await thisFactory.LoadBlockAsync(block, cancellationToken);

        //Assert
        await Assert.That(foreign.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(foreignCode).IsEqualTo(ErrorHandling.ForbiddenCode);
        await Assert.That(otherRole.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(unknown.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(unknownCode).IsEqualTo(ObservationBlockCodes.NotFound);
        await Assert.That(untouched.Status).IsEqualTo(ObservationBlockStatus.Pending);
    }

    [Test]
    [Repeat(4)]
    public async Task Withdraw_LeavesNoTrace_WithSimultaneousPublication(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock first = scenario.Block();
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, first);
        ObservationBlock second = scenario.Block(predecessors: new Predecessor(first, LagMinutes: 0));
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, second);
        using HttpClient planner = thisFactory.CreateAuthenticatedClient();
        using HttpClient owner = ClientFor(scenario.Owner);
        PlanResponse draft = await scenario.BuildDraftAsync(planner, cancellationToken);

        //Act
        Task<HttpResponseMessage> publication = planner.PublishAsync(draft.PlanId, idempotencyKey: null, cancellationToken);
        Task<HttpResponseMessage> withdrawal = owner.WithdrawAsync(first.Id, cancellationToken);
        await Task.WhenAll(publication, withdrawal);
        using HttpResponseMessage published = await publication;
        using HttpResponseMessage withdrawn = await withdrawal;
        PlanResponse? plan = await FindPublishedAsync(scenario, planner, cancellationToken);

        //Assert: either the plan was published first and lost both blocks, or it was rejected.
        await Assert.That(withdrawn.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(published.StatusCode).IsEqualTo(plan is null ? HttpStatusCode.Conflict : HttpStatusCode.OK);
        await Assert.That(plan is null || plan.Assignments.Count == 0).IsTrue();
        await Assert.That(await StatusOfAsync(first, cancellationToken)).IsEqualTo(ObservationBlockStatus.Withdrawn);
        await Assert.That(await StatusOfAsync(second, cancellationToken)).IsEqualTo(ObservationBlockStatus.Cancelled);
        await Assert.That(await scenario.ReservedMinutesAsync(thisFactory, cancellationToken)).IsEqualTo(0);
    }

    [Test]
    [Repeat(4)]
    public async Task Withdraw_KeepsSimultaneousManualChange(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock withdrawn = scenario.Block();
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, withdrawn);
        using HttpClient planner = thisFactory.CreateAuthenticatedClient();
        using HttpClient owner = ClientFor(scenario.Owner);
        PlanResponse plan = await PublishAsync(scenario, planner, cancellationToken);
        ObservationBlock added = scenario.Block(durationMinutes: 30);
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, added);
        object assignment = new { obId = added.Id, scenario.TelescopeId, scenario.InstrumentId, start = PlanScenario.Dusk.AddHours(3) };

        //Act
        Task<HttpResponseMessage> change = planner.ChangeAsync(plan.PlanId, new { add = new[] { assignment } }, cancellationToken);
        Task<HttpResponseMessage> withdrawal = owner.WithdrawAsync(withdrawn.Id, cancellationToken);
        HttpResponseMessage[] responses = await Task.WhenAll(change, withdrawal);
        PlanResponse? changed = await FindPublishedAsync(scenario, planner, cancellationToken);

        //Assert
        await Assert.That(responses.All(r => r.StatusCode == HttpStatusCode.OK)).IsTrue();
        await Assert.That(changed!.Assignments.Single().ObId).IsEqualTo(added.Id);
        await Assert.That(await scenario.ReservedMinutesAsync(thisFactory, cancellationToken)).IsEqualTo(30);
    }

    [Test]
    [Repeat(4)]
    public async Task Withdraw_LeavesNoPendingDependent_WithSimultaneousSubmission(CancellationToken cancellationToken)
    {
        //Arrange
        ProgramScenario scenario = await ProgramScenario.CreateAsync(thisFactory, cancellationToken);
        int block = await scenario.StoreBlockAsync(thisFactory, withdrawn: false, cancellationToken);
        NewObservationBlock dependent = scenario.Block(clientKey: null, new NewDependency(ClientKey: null, block, LagMinutes: 0));
        using HttpClient owner = ClientFor(scenario.Owner);

        //Act
        Task<HttpResponseMessage> submission = owner.SubmitAsync(scenario.ProgramId, [dependent], cancellationToken);
        Task<HttpResponseMessage> withdrawal = owner.WithdrawAsync(block, cancellationToken);
        await Task.WhenAll(submission, withdrawal);
        using HttpResponseMessage submitted = await submission;
        using HttpResponseMessage withdrawn = await withdrawal;
        string query = FormattableString.Invariant($"programId={scenario.ProgramId}&status={ObservationBlockStatus.Pending}");
        PageResponse<ObservationBlockResponse> pending = await owner.ListBlocksAsync(query, cancellationToken);

        //Assert
        await Assert.That(withdrawn.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(submitted.StatusCode is HttpStatusCode.Created or HttpStatusCode.UnprocessableEntity).IsTrue();
        await Assert.That(pending.Items).IsEmpty();
    }
    #endregion
}