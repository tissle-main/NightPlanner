using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NightPlanner.Api.Features.Plans;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Idempotency;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Programs;

namespace NightPlanner.Api.IntegrationTests.Plans;

[ClassDataSource<ApiFactory>(Shared = SharedType.PerTestSession)]
public sealed class PublishPlanTests(ApiFactory thisFactory)
{
    private async Task WithdrawAsync(ObservationBlock block, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = thisFactory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        ScienceProgram program = await db.Programs.SingleAsync(p => p.Id == block.ProgramId, cancellationToken);
        ObservationBlock stored = await db.ObservationBlocks.SingleAsync(o => o.Id == block.Id, cancellationToken);
        stored.Withdraw(program);
        await db.SaveChangesAsync(cancellationToken);
    }

    [Test]
    public async Task Publish_SchedulesBlocksAndReservesQuota(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock first = scenario.Block();
        ObservationBlock second = scenario.Block(durationMinutes: 45);
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, first, second);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        PlanResponse draft = await scenario.BuildDraftAsync(client, cancellationToken);

        //Act
        using HttpResponseMessage response = await client.PublishAsync(draft.PlanId, idempotencyKey: null, cancellationToken);
        PlanResponse? published = await response.Content.ReadFromJsonAsync<PlanResponse>(cancellationToken);
        ObservationBlock storedFirst = await thisFactory.LoadBlockAsync(first.Id, cancellationToken);
        ObservationBlock storedSecond = await thisFactory.LoadBlockAsync(second.Id, cancellationToken);
        int reserved = await scenario.ReservedMinutesAsync(thisFactory, cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(published?.Status).IsEqualTo(nameof(NightPlanStatus.Published));
        await Assert.That(published?.PublishedAt).IsNotNull();
        await Assert.That(storedFirst.Status).IsEqualTo(ObservationBlockStatus.Scheduled);
        await Assert.That(storedSecond.Status).IsEqualTo(ObservationBlockStatus.Scheduled);
        await Assert.That(reserved).IsEqualTo(105);
    }

    [Test]
    public async Task Publish_ReturnsViolationsAndChangesNothing_WhenBlockWasWithdrawn(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock first = scenario.Block();
        ObservationBlock second = scenario.Block();
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, first, second);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        PlanResponse draft = await scenario.BuildDraftAsync(client, cancellationToken);
        await WithdrawAsync(first, cancellationToken);
        Uri planPath = new($"/api/plans/{draft.PlanId}", UriKind.Relative);

        //Act
        using HttpResponseMessage response = await client.PublishAsync(draft.PlanId, "after-withdrawal", cancellationToken);
        string? code = await response.ReadCodeAsync(cancellationToken);
        string violations = await response.ReadViolationsAsync(cancellationToken);
        PlanResponse? stored = await client.GetFromJsonAsync<PlanResponse>(planPath, cancellationToken);
        ObservationBlock untouched = await thisFactory.LoadBlockAsync(second.Id, cancellationToken);
        int reserved = await scenario.ReservedMinutesAsync(thisFactory, cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(code).IsEqualTo(ProblemResults.PlanConflictCode);
        await Assert.That(violations).IsEqualTo($"I10:{first.Id}");
        await Assert.That(stored?.Status).IsEqualTo(nameof(NightPlanStatus.Draft));
        await Assert.That(untouched.Status).IsEqualTo(ObservationBlockStatus.Pending);
        await Assert.That(reserved).IsEqualTo(0);
    }

    [Test]
    public async Task Publish_ReplaysResponse_ForSameKey(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, scenario.Block());
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        PlanResponse draft = await scenario.BuildDraftAsync(client, cancellationToken);
        string key = Guid.NewGuid().ToString();

        //Act
        using HttpResponseMessage first = await client.PublishAsync(draft.PlanId, key, cancellationToken);
        using HttpResponseMessage second = await client.PublishAsync(draft.PlanId, key, cancellationToken);
        using HttpResponseMessage withoutKey = await client.PublishAsync(draft.PlanId, idempotencyKey: null, cancellationToken);
        string firstBody = await first.Content.ReadAsStringAsync(cancellationToken);
        string secondBody = await second.Content.ReadAsStringAsync(cancellationToken);
        string? codeWithoutKey = await withoutKey.ReadCodeAsync(cancellationToken);
        int reserved = await scenario.ReservedMinutesAsync(thisFactory, cancellationToken);

        //Assert
        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(second.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(secondBody).IsEqualTo(firstBody);
        await Assert.That(codeWithoutKey).IsEqualTo(ErrorCodes.PlanInvalidTransition);
        await Assert.That(reserved).IsEqualTo(60);
    }

    [Test]
    public async Task Publish_ReplaysResponse_ForSimultaneousRequestsWithSameKey(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, scenario.Block());
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        PlanResponse draft = await scenario.BuildDraftAsync(client, cancellationToken);
        string key = Guid.NewGuid().ToString();

        //Act
        IEnumerable<Task<HttpResponseMessage>> requests = Enumerable.Range(0, 6).Select(
            _ => client.PublishAsync(draft.PlanId, key, cancellationToken)
        );
        HttpResponseMessage[] responses = await Task.WhenAll(requests);
        int reserved = await scenario.ReservedMinutesAsync(thisFactory, cancellationToken);
        bool allSucceeded = responses.All(r => r.StatusCode == HttpStatusCode.OK);

        //Assert
        await Assert.That(allSucceeded).IsTrue();
        await Assert.That(reserved).IsEqualTo(60);
    }

    [Test]
    public async Task Publish_RejectsKey_UsedForAnotherPlanOrTooLong(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        PlanScenario other = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        using HttpClient otherUser = thisFactory.CreateAuthenticatedClient("another-planner");
        PlanResponse draft = await scenario.BuildDraftAsync(client, cancellationToken);
        PlanResponse otherDraft = await other.BuildDraftAsync(client, cancellationToken);
        string key = Guid.NewGuid().ToString();
        using HttpResponseMessage published = await client.PublishAsync(draft.PlanId, key, cancellationToken);

        //Act
        using HttpResponseMessage reused = await client.PublishAsync(otherDraft.PlanId, key, cancellationToken);
        using HttpResponseMessage tooLong = await client.PublishAsync(
            planId: otherDraft.PlanId,
            idempotencyKey: new string('k', IdempotencyRecord.KeyMaxLength + 1),
            cancellationToken: cancellationToken
        );
        using HttpResponseMessage ofOtherUser = await otherUser.PublishAsync(otherDraft.PlanId, key, cancellationToken);
        string? reusedCode = await reused.ReadCodeAsync(cancellationToken);
        string? tooLongCode = await tooLong.ReadCodeAsync(cancellationToken);

        //Assert
        await Assert.That(published.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(reused.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(reusedCode).IsEqualTo(IdempotencyCodes.KeyReused);
        await Assert.That(tooLongCode).IsEqualTo(IdempotencyCodes.KeyInvalid);
        await Assert.That(ofOtherUser.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    [Repeat(4)]
    public async Task Publish_SucceedsOnce_ForSimultaneousPlansOfOneNight(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, scenario.Block(), scenario.Block());
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        List<PlanResponse> drafts = [];
        for(int i = 0; i < 6; i++)
        {
            drafts.Add(await scenario.BuildDraftAsync(client, cancellationToken));
        }

        //Act
        IEnumerable<Task<HttpResponseMessage>> requests = drafts.Select(d => client.PublishAsync(d.PlanId, idempotencyKey: null, cancellationToken));
        HttpResponseMessage[] responses = await Task.WhenAll(requests);
        string?[] codes = await Task.WhenAll(responses.Where(r => !r.IsSuccessStatusCode).Select(r => r.ReadCodeAsync(cancellationToken)));
        int reserved = await scenario.ReservedMinutesAsync(thisFactory, cancellationToken);
        int succeeded = responses.Count(r => r.StatusCode == HttpStatusCode.OK);
        int rejected = responses.Count(r => r.StatusCode == HttpStatusCode.Conflict);
        bool sameCode = codes.All(c => c == PlanCodes.NightAlreadyPublished);

        //Assert
        await Assert.That(succeeded).IsEqualTo(1);
        await Assert.That(rejected).IsEqualTo(5);
        await Assert.That(sameCode).IsTrue();
        await Assert.That(reserved).IsEqualTo(120);
    }

    [Test]
    [Repeat(4)]
    public async Task Publish_KeepsQuota_ForSimultaneousPlansOfDifferentSites(CancellationToken cancellationToken)
    {
        //Arrange: every site plans 240 minutes of one program, which has 600.
        PlanScenario owner = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        List<PlanResponse> drafts = [];
        for(int i = 0; i < 5; i++)
        {
            PlanScenario site = await PlanScenario.CreateAsync(thisFactory, cancellationToken) with
            {
                ProgramId = owner.ProgramId,
            };
            await PlanScenario.StoreAsync(thisFactory, cancellationToken, site.Block(durationMinutes: 120), site.Block(durationMinutes: 120));
            drafts.Add(await site.BuildDraftAsync(client, cancellationToken));
        }

        //Act
        IEnumerable<Task<HttpResponseMessage>> requests = drafts.Select(d => client.PublishAsync(d.PlanId, idempotencyKey: null, cancellationToken));
        HttpResponseMessage[] responses = await Task.WhenAll(requests);
        string?[] codes = await Task.WhenAll(responses.Where(r => !r.IsSuccessStatusCode).Select(r => r.ReadCodeAsync(cancellationToken)));
        int reserved = await owner.ReservedMinutesAsync(thisFactory, cancellationToken);
        int succeeded = responses.Count(r => r.StatusCode == HttpStatusCode.OK);
        int rejected = responses.Count(r => r.StatusCode == HttpStatusCode.Conflict);
        bool sameCode = codes.All(c => c == ProblemResults.PlanConflictCode);

        //Assert
        await Assert.That(succeeded).IsEqualTo(2);
        await Assert.That(rejected).IsEqualTo(3);
        await Assert.That(sameCode).IsTrue();
        await Assert.That(reserved).IsEqualTo(480);
    }

    [Test]
    public async Task GetPublished_IsAvailableForEveryRole_AndHidesDrafts(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, scenario.Block());
        using HttpClient planner = thisFactory.CreateAuthenticatedClient();
        using HttpClient analyst = thisFactory.CreateAuthenticatedClient(role: Roles.Analyst);
        PlanResponse draft = await scenario.BuildDraftAsync(planner, cancellationToken);
        Uri path = new(scenario.PublishedPlanPath, UriKind.Relative);

        //Act
        using HttpResponseMessage before = await analyst.GetAsync(path, cancellationToken);
        string? codeBefore = await before.ReadCodeAsync(cancellationToken);
        using HttpResponseMessage publication = await planner.PublishAsync(draft.PlanId, idempotencyKey: null, cancellationToken);
        PlanResponse? published = await analyst.GetFromJsonAsync<PlanResponse>(path, cancellationToken);

        //Assert
        await Assert.That(codeBefore).IsEqualTo(PlanCodes.NotPublished);
        await Assert.That(publication.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(published?.PlanId).IsEqualTo(draft.PlanId);
        await Assert.That(published?.Assignments.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Publish_ReturnsNotFoundAndForbidden(CancellationToken cancellationToken)
    {
        //Arrange
        using HttpClient planner = thisFactory.CreateAuthenticatedClient();
        using HttpClient analyst = thisFactory.CreateAuthenticatedClient(role: Roles.Analyst);
        int[] removed = [1];

        //Act
        using HttpResponseMessage unknown = await planner.PublishAsync(Guid.NewGuid(), Guid.NewGuid().ToString(), cancellationToken);
        using HttpResponseMessage publish = await analyst.PublishAsync(Guid.NewGuid(), idempotencyKey: null, cancellationToken);
        using HttpResponseMessage change = await analyst.ChangeAsync(Guid.NewGuid(), new { remove = removed }, cancellationToken);
        string? code = await unknown.ReadCodeAsync(cancellationToken);

        //Assert
        await Assert.That(unknown.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(code).IsEqualTo(PlanCodes.NotFound);
        await Assert.That(publish.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(change.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
    }
}