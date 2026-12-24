using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using NightPlanner.Api.Features.ObservationBlocks;
using NightPlanner.Api.Features.Plans;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.ObservationBlocks;

namespace NightPlanner.Api.IntegrationTests.Plans;

[ClassDataSource<ApiFactory>(Shared = SharedType.PerTestSession)]
public sealed class ChangeAssignmentsTests(ApiFactory thisFactory)
{
    #region Static
    private static string Describe(PlanResponse? plan)
    {
        IEnumerable<string> assignments = (plan?.Assignments ?? []).Select(
            a => string.Create(CultureInfo.InvariantCulture, $"{a.ObId}:{a.Start:HH:mm}-{a.End:HH:mm}")
        );
        return string.Join(' ', assignments);
    }
    private static object Addition(PlanScenario scenario, ObservationBlock block, int minute)
    {
        return new { obId = block.Id, scenario.TelescopeId, scenario.InstrumentId, start = PlanScenario.Dusk.AddMinutes(minute) };
    }
    private static async Task<Guid> PublishAsync(PlanScenario scenario, HttpClient client, CancellationToken cancellationToken)
    {
        PlanResponse draft = await scenario.BuildDraftAsync(client, cancellationToken);
        using HttpResponseMessage response = await client.PublishAsync(draft.PlanId, idempotencyKey: null, cancellationToken);
        response.EnsureSuccessStatusCode();
        return draft.PlanId;
    }
    #endregion

    #region Instance
    [Test]
    public async Task Change_AddsMovesAndRemovesTogether(CancellationToken cancellationToken)
    {
        //Arrange: the plan is 22:00-23:00 and 23:00-00:00, the third block comes later.
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock removed = scenario.Block();
        ObservationBlock moved = scenario.Block();
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, removed, moved);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        Guid planId = await PublishAsync(scenario, client, cancellationToken);
        ObservationBlock added = scenario.Block(durationMinutes: 30);
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, added);
        object changes = new
        {
            add = new[] { Addition(scenario, added, minute: 60) },
            move = new[] { new { obId = moved.Id, start = PlanScenario.Dusk } },
            remove = new[] { removed.Id },
        };

        //Act
        using HttpResponseMessage response = await client.ChangeAsync(planId, changes, cancellationToken);
        PlanResponse? plan = await response.Content.ReadFromJsonAsync<PlanResponse>(cancellationToken);
        ObservationBlock storedRemoved = await thisFactory.LoadBlockAsync(removed.Id, cancellationToken);
        ObservationBlock storedAdded = await thisFactory.LoadBlockAsync(added.Id, cancellationToken);
        int reserved = await scenario.ReservedMinutesAsync(thisFactory, cancellationToken);
        string described = Describe(plan);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(described).IsEqualTo($"{moved.Id}:22:00-23:00 {added.Id}:23:00-23:30");
        await Assert.That(storedRemoved.Status).IsEqualTo(ObservationBlockStatus.Pending);
        await Assert.That(storedRemoved.LastReturnReason).IsEqualTo(ReturnReason.Removed);
        await Assert.That(storedAdded.Status).IsEqualTo(ObservationBlockStatus.Scheduled);
        await Assert.That(reserved).IsEqualTo(90);
    }

    [Test]
    public async Task Change_ReturnsViolationsAndChangesNothing(CancellationToken cancellationToken)
    {
        //Arrange: the removal is allowed on its own, the overlapping addition is not.
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock first = scenario.Block();
        ObservationBlock second = scenario.Block();
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, first, second);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        Guid planId = await PublishAsync(scenario, client, cancellationToken);
        ObservationBlock added = scenario.Block();
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, added);
        object changes = new
        {
            add = new[] { Addition(scenario, added, minute: 90) },
            remove = new[] { first.Id },
        };

        //Act
        using HttpResponseMessage response = await client.ChangeAsync(planId, changes, cancellationToken);
        string? code = await response.ReadCodeAsync(cancellationToken);
        string violations = await response.ReadViolationsAsync(cancellationToken);
        PlanResponse? plan = await client.GetFromJsonAsync<PlanResponse>(new Uri(scenario.PublishedPlanPath, UriKind.Relative), cancellationToken);
        ObservationBlock storedFirst = await thisFactory.LoadBlockAsync(first.Id, cancellationToken);
        int reserved = await scenario.ReservedMinutesAsync(thisFactory, cancellationToken);
        string described = Describe(plan);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(code).IsEqualTo(ProblemResults.PlanConflictCode);
        await Assert.That(violations).IsEqualTo($"I6:{added.Id}");
        await Assert.That(described).IsEqualTo($"{first.Id}:22:00-23:00 {second.Id}:23:00-00:00");
        await Assert.That(storedFirst.Status).IsEqualTo(ObservationBlockStatus.Scheduled);
        await Assert.That(reserved).IsEqualTo(120);
    }

    [Test]
    [Arguments(65, HttpStatusCode.OK)]
    [Arguments(64, HttpStatusCode.Conflict)]
    public async Task Change_RequiresTimeToSlew(int minute, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock planned = scenario.Block();
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, planned);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        Guid planId = await PublishAsync(scenario, client, cancellationToken);
        PlanScenario distant = scenario with
        {
            TargetId = await PlanScenario.AddDistantTargetAsync(thisFactory, scenario, cancellationToken),
        };
        ObservationBlock added = distant.Block();
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, added);

        //Act
        using HttpResponseMessage response = await client.ChangeAsync(
            planId: planId,
            changes: new { add = new[] { Addition(scenario, added, minute) } },
            cancellationToken: cancellationToken
        );
        string violations = response.IsSuccessStatusCode ? "" : await response.ReadViolationsAsync(cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(expected);
        await Assert.That(violations).IsEqualTo(expected == HttpStatusCode.OK ? "" : $"I12:{added.Id}");
    }

    [Test]
    public async Task Change_ReportsDependentBlock_WhenPredecessorIsRemoved(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock predecessor = scenario.Block();
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, predecessor);
        ObservationBlock dependent = scenario.Block(durationMinutes: 60, maxCloudCover: 30m, new Predecessor(predecessor, LagMinutes: 0));
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, dependent);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        Guid planId = await PublishAsync(scenario, client, cancellationToken);

        //Act
        using HttpResponseMessage response = await client.ChangeAsync(planId, new { remove = new[] { predecessor.Id } }, cancellationToken);
        string violations = await response.ReadViolationsAsync(cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(violations).IsEqualTo($"I8:{dependent.Id}");
    }

    [Test]
    public async Task Change_ReportsQuota_WhenAddedBlockDoesNotFit(CancellationToken cancellationToken)
    {
        //Arrange: another site has reserved 480 of 600 minutes, this plan has 60 more.
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, scenario.Block());
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        Guid planId = await PublishAsync(scenario, client, cancellationToken);
        for(int i = 0; i < 2; i++)
        {
            PlanScenario site = await PlanScenario.CreateAsync(thisFactory, cancellationToken) with
            {
                ProgramId = scenario.ProgramId,
            };
            await PlanScenario.StoreAsync(thisFactory, cancellationToken, site.Block(durationMinutes: 240));
            await PublishAsync(site, client, cancellationToken);
        }
        ObservationBlock tooLong = scenario.Block(durationMinutes: 65);
        ObservationBlock exact = scenario.Block(durationMinutes: 60);
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, tooLong, exact);

        object tooLongAddition = new { add = new[] { Addition(scenario, tooLong, minute: 60) } };
        object exactAddition = new { add = new[] { Addition(scenario, exact, minute: 60) } };

        //Act
        using HttpResponseMessage rejected = await client.ChangeAsync(planId, tooLongAddition, cancellationToken);
        using HttpResponseMessage accepted = await client.ChangeAsync(planId, exactAddition, cancellationToken);
        string violations = await rejected.ReadViolationsAsync(cancellationToken);
        int reserved = await scenario.ReservedMinutesAsync(thisFactory, cancellationToken);

        //Assert
        await Assert.That(violations).Contains($"I9:{tooLong.Id}");
        await Assert.That(accepted.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(reserved).IsEqualTo(PlanScenario.AllocatedMinutes);
    }

    [Test]
    public async Task Change_RejectsDraftAndUnknownBlocks(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        PlanScenario other = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock block = scenario.Block();
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, block);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        PlanResponse draft = await other.BuildDraftAsync(client, cancellationToken);
        Guid planId = await PublishAsync(scenario, client, cancellationToken);
        object unknownBlock = new { obId = int.MaxValue, scenario.TelescopeId, scenario.InstrumentId, start = PlanScenario.Dusk };
        object foreignTelescope = new { obId = block.Id, other.TelescopeId };

        //Act
        using HttpResponseMessage ofDraft = await client.ChangeAsync(draft.PlanId, new { remove = new[] { block.Id } }, cancellationToken);
        using HttpResponseMessage unassigned = await client.ChangeAsync(planId, new { remove = new[] { int.MaxValue } }, cancellationToken);
        using HttpResponseMessage unknown = await client.ChangeAsync(planId, new { add = new[] { unknownBlock } }, cancellationToken);
        using HttpResponseMessage foreign = await client.ChangeAsync(planId, new { move = new[] { foreignTelescope } }, cancellationToken);
        string? draftCode = await ofDraft.ReadCodeAsync(cancellationToken);
        string? unassignedCode = await unassigned.ReadCodeAsync(cancellationToken);
        string unknownBody = await unknown.Content.ReadAsStringAsync(cancellationToken);
        string foreignViolations = await foreign.ReadViolationsAsync(cancellationToken);

        //Assert
        await Assert.That(draftCode).IsEqualTo(ErrorCodes.PlanInvalidTransition);
        await Assert.That(unassignedCode).IsEqualTo(ErrorCodes.PlanAssignmentNotFound);
        await Assert.That(unknown.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(unknownBody).Contains(ObservationBlockCodes.NotFound);
        await Assert.That(foreignViolations).IsEqualTo($"I5:{block.Id}");
    }

    [Test]
    [Arguments("{}", PlanCodes.ChangesSizeInvalid)]
    [Arguments("""{"remove":[1,1]}""", PlanCodes.ChangesObDuplicate)]
    [Arguments("""{"remove":[1],"move":[{"obId":1,"telescopeId":1}]}""", PlanCodes.ChangesObDuplicate)]
    [Arguments("""{"add":[{"obId":1,"telescopeId":1,"instrumentId":1}]}""", RequestErrors.FieldRequiredCode)]
    [Arguments("""{"move":[{"obId":1}]}""", RequestErrors.FieldRequiredCode)]
    [Arguments("""{"move":[null]}""", RequestErrors.FieldRequiredCode)]
    [Arguments("""{"move":[{"obId":1,"start":"9999-12-31T23:59:00Z"}]}""", PlanCodes.StartInvalid)]
    public async Task Change_RejectsInvalidRequest(string body, string expectedCode, CancellationToken cancellationToken)
    {
        //Arrange
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        using StringContent content = new(body, System.Text.Encoding.UTF8, "application/json");

        //Act
        using HttpResponseMessage response = await client.PatchAsync(
            requestUri: new Uri($"/api/plans/{Guid.NewGuid()}/assignments", UriKind.Relative),
            content: content,
            cancellationToken: cancellationToken
        );
        string problem = await response.Content.ReadAsStringAsync(cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(problem).Contains($"\"{expectedCode}\"");
    }

    [Test]
    [Arguments("0001-01-01T00:00:00Z", HttpStatusCode.Conflict, ProblemResults.PlanConflictCode)]
    [Arguments("9000-01-01T00:00:00Z", HttpStatusCode.Conflict, ProblemResults.PlanConflictCode)]
    [Arguments("2027-02-20T22:00:00+02:00", HttpStatusCode.UnprocessableEntity, ErrorCodes.TimeNotUtc)]
    [Arguments("2027-02-20T22:00:30Z", HttpStatusCode.UnprocessableEntity, ErrorCodes.TimeNotWholeMinute)]
    public async Task Change_RejectsStart_OutsideNightOrNotInWholeUtcMinutes(
        string start,
        HttpStatusCode expectedStatus,
        string expectedCode,
        CancellationToken cancellationToken
    )
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock moved = scenario.Block();
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, moved, scenario.Block());
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        Guid planId = await PublishAsync(scenario, client, cancellationToken);
        object changes = new { move = new[] { new { obId = moved.Id, start } } };

        //Act
        using HttpResponseMessage response = await client.ChangeAsync(planId, changes, cancellationToken);
        string? code = await response.ReadCodeAsync(cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(expectedStatus);
        await Assert.That(code).IsEqualTo(expectedCode);
    }

    [Test]
    [Repeat(4)]
    public async Task Change_AppliesOnlyOneOfSimultaneousOverlappingAdditions(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        Guid planId = await PublishAsync(scenario, client, cancellationToken);
        ObservationBlock[] blocks = Enumerable.Range(0, 5).Select(_ => scenario.Block()).ToArray();
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, blocks);

        //Act
        IEnumerable<Task<HttpResponseMessage>> requests = blocks.Select(b =>
        {
            object changes = new { add = new[] { Addition(scenario, b, minute: 30) } };
            return client.ChangeAsync(planId, changes, cancellationToken);
        });
        HttpResponseMessage[] responses = await Task.WhenAll(requests);
        int reserved = await scenario.ReservedMinutesAsync(thisFactory, cancellationToken);
        int succeeded = responses.Count(r => r.StatusCode == HttpStatusCode.OK);
        int rejected = responses.Count(r => r.StatusCode == HttpStatusCode.Conflict);

        //Assert
        await Assert.That(succeeded).IsEqualTo(1);
        await Assert.That(rejected).IsEqualTo(4);
        await Assert.That(reserved).IsEqualTo(60);
    }
    #endregion
}