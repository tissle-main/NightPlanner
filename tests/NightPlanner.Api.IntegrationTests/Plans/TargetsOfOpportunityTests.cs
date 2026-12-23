using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NightPlanner.Api.Features.ObservationBlocks;
using NightPlanner.Api.Features.Plans;
using NightPlanner.Api.Features.TargetsOfOpportunity;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Idempotency;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.TargetsOfOpportunity;

namespace NightPlanner.Api.IntegrationTests.Plans;

[ClassDataSource<ApiFactory>(Shared = SharedType.PerTestSession)]
public sealed class TargetsOfOpportunityTests(ApiFactory thisFactory)
{
    #region Static
    private static CreateTooRequest Request(PlanScenario scenario, int windowStart, int deadline, int durationMinutes = 60)
    {
        return new CreateTooRequest(
            TargetId: scenario.TargetId,
            DurationMinutes: durationMinutes,
            RequiredCapabilities: [scenario.Capability],
            MaxCloudCover: 30m,
            MaxSeeing: 1.2m,
            WindowStart: PlanScenario.Dusk.AddMinutes(windowStart),
            Deadline: PlanScenario.Dusk.AddMinutes(deadline)
        );
    }
    private static async Task<HttpResponseMessage> CreateAsync(
        HttpClient client,
        int siteId,
        object body,
        string? idempotencyKey,
        CancellationToken cancellationToken
    )
    {
        using HttpRequestMessage request = new(HttpMethod.Post, new Uri(FormattableString.Invariant($"/api/sites/{siteId}/too"), UriKind.Relative));
        request.Content = JsonContent.Create(body);
        if(idempotencyKey is not null)
        {
            request.Headers.Add(IdempotentRequest.HeaderName, idempotencyKey);
        }
        return await client.SendAsync(request, cancellationToken);
    }
    private static async Task<Guid> PublishAsync(PlanScenario scenario, HttpClient client, CancellationToken cancellationToken)
    {
        PlanResponse draft = await scenario.BuildDraftAsync(client, cancellationToken);
        using HttpResponseMessage response = await client.PublishAsync(draft.PlanId, idempotencyKey: null, cancellationToken);
        response.EnsureSuccessStatusCode();
        return draft.PlanId;
    }
    private static async Task<string> DescribePlanAsync(PlanScenario scenario, HttpClient client, CancellationToken cancellationToken)
    {
        PlanResponse? plan = await client.GetFromJsonAsync<PlanResponse>(new Uri(scenario.PublishedPlanPath, UriKind.Relative), cancellationToken);
        IEnumerable<string> assignments = plan!.Assignments.Select(
            a => string.Create(CultureInfo.InvariantCulture, $"{(a.IsToo ? "ToO" : a.ObId)}:{a.Start:HH:mm}-{a.End:HH:mm}")
        );
        return string.Create(CultureInfo.InvariantCulture, $"{string.Join(' ', assignments)} = {plan.PlanValue:0}");
    }
    private static async Task<string> DescribeReasonsAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        JsonElement problem = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        IEnumerable<string> reasons = problem.GetProperty(ProblemResults.TelescopesExtension).EnumerateArray().Select(
            t => $"{t.GetProperty("telescopeId").GetInt32()}:{t.GetProperty("night").GetString() ?? "-"}:{t.GetProperty("reason").GetString()}"
        );
        return string.Join(' ', reasons);
    }
    #endregion

    #region Instance
    private async Task<int> CountTargetsAsync(PlanScenario scenario, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = thisFactory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.ObservationBlocks.CountAsync(o => o.TargetId == scenario.TargetId && o.ProgramId == null, cancellationToken);
    }

    [Test]
    public async Task Create_DisplacesBlockAndPlacesItAgain(CancellationToken cancellationToken)
    {
        //Arrange: the plan is 22:00-23:00, 23:00-23:30; the night ends at 02:00.
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock first = scenario.Block();
        ObservationBlock second = scenario.Block(durationMinutes: 30);
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, first, second);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        Guid planId = await PublishAsync(scenario, client, cancellationToken);

        //Act
        using HttpResponseMessage response = await CreateAsync(
            client: client,
            siteId: scenario.SiteId,
            body: Request(scenario, 60, 120),
            idempotencyKey: null,
            cancellationToken: cancellationToken
        );
        TooResponse? created = await response.Content.ReadFromJsonAsync<TooResponse>(cancellationToken);
        string plan = await DescribePlanAsync(scenario, client, cancellationToken);
        ObservationBlock displaced = await thisFactory.LoadBlockAsync(second.Id, cancellationToken);
        ObservationBlockResponse? target = await client.GetFromJsonAsync<ObservationBlockResponse>(response.Headers.Location, cancellationToken);
        int reserved = await scenario.ReservedMinutesAsync(thisFactory, cancellationToken);
        DisplacedBlockResponse only = created!.Displaced.Single();

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(plan).IsEqualTo($"{first.Id}:22:00-23:00 ToO:23:00-00:00 {second.Id}:00:00-00:30 = 150");
        await Assert.That(created.PlanId).IsEqualTo(planId);
        await Assert.That(created.TelescopeId).IsEqualTo(scenario.TelescopeId);
        await Assert.That(created.DisplacedValue).IsEqualTo(50m);
        await Assert.That(only.ObId).IsEqualTo(second.Id);
        await Assert.That(only.Cause).IsEqualTo(DisplacedBlockResponse.OverlapCause);
        await Assert.That(only.Replacement?.Start).IsEqualTo(PlanScenario.Dusk.AddMinutes(120));
        await Assert.That(displaced.Status).IsEqualTo(ObservationBlockStatus.Scheduled);
        await Assert.That(displaced.LastReturnReason).IsEqualTo(ReturnReason.Preempted);
        await Assert.That(target?.IsToo).IsTrue();
        await Assert.That(target?.Status).IsEqualTo(ObservationBlockStatus.Scheduled);
        await Assert.That(reserved).IsEqualTo(90);
    }

    [Test]
    public async Task Create_ReturnsBlockToPendingAndReleasesQuota_WhenNothingIsFree(CancellationToken cancellationToken)
    {
        //Arrange: the blocks take the whole night.
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock first = scenario.Block(durationMinutes: 180);
        ObservationBlock second = scenario.Block();
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, first, second);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        await PublishAsync(scenario, client, cancellationToken);

        //Act
        using HttpResponseMessage response = await CreateAsync(
            client: client,
            siteId: scenario.SiteId,
            body: Request(scenario, 0, 240),
            idempotencyKey: null,
            cancellationToken: cancellationToken
        );
        string plan = await DescribePlanAsync(scenario, client, cancellationToken);
        ObservationBlock displaced = await thisFactory.LoadBlockAsync(second.Id, cancellationToken);
        int reserved = await scenario.ReservedMinutesAsync(thisFactory, cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(plan).IsEqualTo($"{first.Id}:22:00-01:00 ToO:01:00-02:00 = 300");
        await Assert.That(displaced.Status).IsEqualTo(ObservationBlockStatus.Pending);
        await Assert.That(displaced.LastReturnReason).IsEqualTo(ReturnReason.Preempted);
        await Assert.That(reserved).IsEqualTo(180);
    }

    [Test]
    public async Task Create_CreatesOneTarget_ForSequentialAndSimultaneousRequestsWithSameKey(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, scenario.Block());
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        await PublishAsync(scenario, client, cancellationToken);
        CreateTooRequest request = Request(scenario, 0, 120);
        string key = Guid.NewGuid().ToString();

        //Act
        IEnumerable<Task<HttpResponseMessage>> parallel = Enumerable.Range(0, 6).Select(
            _ => CreateAsync(client, scenario.SiteId, request, key, cancellationToken)
        );
        HttpResponseMessage[] simultaneous = await Task.WhenAll(parallel);
        using HttpResponseMessage later = await CreateAsync(client, scenario.SiteId, request, key, cancellationToken);
        using HttpResponseMessage reused = await CreateAsync(client, scenario.SiteId, Request(scenario, 0, 121), key, cancellationToken);
        string[] bodies = await Task.WhenAll(simultaneous.Append(later).Select(r => r.Content.ReadAsStringAsync(cancellationToken)));
        string? reusedCode = await reused.ReadCodeAsync(cancellationToken);
        int count = await CountTargetsAsync(scenario, cancellationToken);
        bool allCreated = simultaneous.Append(later).All(r => r.StatusCode == HttpStatusCode.Created);

        //Assert
        await Assert.That(allCreated).IsTrue();
        await Assert.That(bodies.Distinct().Count()).IsEqualTo(1);
        await Assert.That(reusedCode).IsEqualTo(IdempotencyCodes.KeyReused);
        await Assert.That(count).IsEqualTo(1);
    }

    [Test]
    public async Task Create_GivesReasonsAndChangesNothing_WhenNothingFits(CancellationToken cancellationToken)
    {
        //Arrange: the first target takes the only hour of the second one; the rejected key can be used again.
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock block = scenario.Block();
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, block);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        string key = Guid.NewGuid().ToString();
        CreateTooRequest request = Request(scenario, 60, 120);

        //Act
        using HttpResponseMessage unpublished = await CreateAsync(client, scenario.SiteId, request, key, cancellationToken);
        await PublishAsync(scenario, client, cancellationToken);
        using HttpResponseMessage created = await CreateAsync(client, scenario.SiteId, request, key, cancellationToken);
        string before = await DescribePlanAsync(scenario, client, cancellationToken);
        using HttpResponseMessage occupied = await CreateAsync(client, scenario.SiteId, request, idempotencyKey: null, cancellationToken);
        using HttpResponseMessage noNight = await CreateAsync(
            client: client,
            siteId: scenario.SiteId,
            body: Request(scenario, 300, 400),
            idempotencyKey: null,
            cancellationToken: cancellationToken
        );
        string after = await DescribePlanAsync(scenario, client, cancellationToken);
        string? code = await occupied.ReadCodeAsync(cancellationToken);
        string unpublishedReasons = await DescribeReasonsAsync(unpublished, cancellationToken);
        string occupiedReasons = await DescribeReasonsAsync(occupied, cancellationToken);
        string noNightReasons = await DescribeReasonsAsync(noNight, cancellationToken);
        int count = await CountTargetsAsync(scenario, cancellationToken);

        //Assert
        await Assert.That(created.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(occupied.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(code).IsEqualTo(ProblemResults.TooNotPlaceableCode);
        await Assert.That(unpublishedReasons).IsEqualTo($"{scenario.TelescopeId}:{PlanScenario.Date}:{RejectionReasons.NoPublishedPlan}");
        await Assert.That(occupiedReasons).IsEqualTo($"{scenario.TelescopeId}:{PlanScenario.Date}:{UnscheduledReasons.NoFreeTime}");
        await Assert.That(noNightReasons).IsEqualTo($"{scenario.TelescopeId}:-:{UnscheduledReasons.NotVisible}");
        await Assert.That(after).IsEqualTo(before);
        await Assert.That(count).IsEqualTo(1);
    }

    [Test]
    [Repeat(4)]
    public async Task Create_KeepsPlanConsistent_WithSimultaneousManualChanges(CancellationToken cancellationToken)
    {
        //Arrange: one hour can hold either a target of opportunity or the added block; the block may also be displaced afterwards.
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        Guid planId = await PublishAsync(scenario, client, cancellationToken);
        ObservationBlock[] blocks = Enumerable.Range(0, 3).Select(_ => scenario.Block()).ToArray();
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, blocks);

        //Act
        IEnumerable<Task<HttpResponseMessage>> changes = blocks.Select(b =>
        {
            object added = new { obId = b.Id, scenario.TelescopeId, scenario.InstrumentId, start = PlanScenario.Dusk };
            return client.ChangeAsync(planId, new { add = new[] { added } }, cancellationToken);
        });
        IEnumerable<Task<HttpResponseMessage>> targets = Enumerable.Range(0, 3).Select(
            _ => CreateAsync(client, scenario.SiteId, Request(scenario, 0, 60), idempotencyKey: null, cancellationToken)
        );
        HttpResponseMessage[] responses = await Task.WhenAll(changes.Concat(targets).ToList());
        PlanResponse? plan = await client.GetFromJsonAsync<PlanResponse>(new Uri(scenario.PublishedPlanPath, UriKind.Relative), cancellationToken);
        int reserved = await scenario.ReservedMinutesAsync(thisFactory, cancellationToken);
        bool onlyExpected = responses.All(
            r => r.StatusCode is HttpStatusCode.OK or HttpStatusCode.Created or HttpStatusCode.Conflict or HttpStatusCode.UnprocessableEntity
        );
        IReadOnlyList<PlanAssignmentResponse> assignments = plan!.Assignments;
        bool overlaps = assignments.Zip(assignments.Skip(1)).Any(p => p.Second.Start < p.First.End);

        //Assert
        await Assert.That(onlyExpected).IsTrue();
        await Assert.That(responses.Count(r => r.StatusCode == HttpStatusCode.Created)).IsEqualTo(1);
        await Assert.That(assignments.Count(a => a.IsToo)).IsEqualTo(1);
        await Assert.That(overlaps).IsFalse();
        await Assert.That(reserved).IsEqualTo(60 * assignments.Count(a => !a.IsToo));
    }

    [Test]
    public async Task Change_KeepsTargetOfOpportunity(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        Guid planId = await PublishAsync(scenario, client, cancellationToken);
        using HttpResponseMessage response = await CreateAsync(
            client: client,
            siteId: scenario.SiteId,
            body: Request(scenario, 0, 240),
            idempotencyKey: null,
            cancellationToken: cancellationToken
        );
        TooResponse? created = await response.Content.ReadFromJsonAsync<TooResponse>(cancellationToken);
        object moved = new { obId = created!.ObId, start = PlanScenario.Dusk.AddMinutes(60) };

        //Act
        using HttpResponseMessage move = await client.ChangeAsync(planId, new { move = new[] { moved } }, cancellationToken);
        using HttpResponseMessage remove = await client.ChangeAsync(planId, new { remove = new[] { created.ObId } }, cancellationToken);
        string? moveCode = await move.ReadCodeAsync(cancellationToken);
        string? removeCode = await remove.ReadCodeAsync(cancellationToken);
        string plan = await DescribePlanAsync(scenario, client, cancellationToken);

        //Assert
        await Assert.That(move.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(moveCode).IsEqualTo(ErrorCodes.TooFixed);
        await Assert.That(removeCode).IsEqualTo(ErrorCodes.TooFixed);
        await Assert.That(plan).IsEqualTo("ToO:22:00-23:00 = 0");
    }

    [Test]
    public async Task Create_RejectsInvalidRequests(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        using HttpClient operatorClient = thisFactory.CreateAuthenticatedClient(role: Roles.Operator);
        CreateTooRequest valid = Request(scenario, 0, 120);
        (CreateTooRequest Request, string Code)[] invalid =
        [
            (valid with { WindowStart = null }, RequestErrors.FieldRequiredCode),
            (valid with { Deadline = valid.WindowStart!.Value.AddDays(8) }, TooCodes.WindowTooLong),
            (valid with { Deadline = valid.WindowStart!.Value.AddMinutes(59) }, ErrorCodes.TooWindowTooShort),
            (valid with { TargetId = int.MaxValue }, ObservationBlockCodes.TargetNotFound),
            (valid with { DurationMinutes = 4 }, ErrorCodes.ObDurationInvalid),
            (valid with { WindowStart = valid.WindowStart!.Value.AddSeconds(1) }, ErrorCodes.TimeNotWholeMinute),
        ];

        //Act
        List<string> wrong = [];
        foreach((CreateTooRequest request, string code) in invalid)
        {
            using HttpResponseMessage response = await CreateAsync(client, scenario.SiteId, request, idempotencyKey: null, cancellationToken);
            string body = await response.Content.ReadAsStringAsync(cancellationToken);
            if(!IsRejectedWith(response.StatusCode, body, code))
            {
                wrong.Add($"{code}: {response.StatusCode} {body}");
            }
        }
        using HttpResponseMessage unknownSite = await CreateAsync(client, int.MaxValue, valid, idempotencyKey: null, cancellationToken);
        using HttpResponseMessage forbidden = await CreateAsync(operatorClient, scenario.SiteId, valid, idempotencyKey: null, cancellationToken);

        //Assert
        await Assert.That(wrong).IsEmpty();
        await Assert.That(unknownSite.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(forbidden.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);

        static bool IsRejectedWith(HttpStatusCode status, string body, string code)
        {
            return status == HttpStatusCode.UnprocessableEntity && body.Contains($"\"{code}\"", StringComparison.Ordinal);
        }
    }
    #endregion
}