using System.Net;
using System.Net.Http.Json;
using NightPlanner.Api.Features.Plans;
using NightPlanner.Api.Features.Plans.Versions;
using NightPlanner.Api.Features.TargetsOfOpportunity;
using NightPlanner.Api.Infrastructure.Paging;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Api.IntegrationTests.ObservationBlocks;
using NightPlanner.Domain.ObservationBlocks;

namespace NightPlanner.Api.IntegrationTests.Plans;

[ClassDataSource<ApiFactory>(Shared = SharedType.PerTestSession)]
public sealed class PlanVersionsTests(ApiFactory thisFactory)
{
    #region Static
    private const string Planner = "planner-1";
    #endregion

    #region Instance
    [Test]
    public async Task Versions_ShowPublicationAndManualChanges_ForSpecificationExample(CancellationToken cancellationToken)
    {
        //Arrange: A 22:00-23:00, B 23:00-23:40, then B moves to 23:30 and C comes at 00:30.
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock a = scenario.Block();
        ObservationBlock b = scenario.Block(durationMinutes: 40);
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, a, b);
        using HttpClient client = thisFactory.CreateAuthenticatedClient(Planner);
        using HttpClient analyst = thisFactory.CreateAuthenticatedClient(role: Roles.Analyst);
        Guid planId = await client.PublishDraftAsync(scenario, cancellationToken);
        ObservationBlock c = scenario.Block(durationMinutes: 30);
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, c);
        object changes = new
        {
            add = new[] { new { obId = c.Id, scenario.TelescopeId, scenario.InstrumentId, start = PlanScenario.Dusk.AddMinutes(150) } },
            move = new[] { new { obId = b.Id, start = PlanScenario.Dusk.AddMinutes(90) } },
        };

        //Act
        using HttpResponseMessage changed = await client.ChangeAsync(planId, changes, cancellationToken);
        PageResponse<PlanVersionResponse> versions = await analyst.ListVersionsAsync(planId, cancellationToken);
        PageResponse<PlanVersionResponse> older = await analyst.ListVersionsAsync(planId, cancellationToken, "?page=2&pageSize=1");
        PageResponse<PlanVersionResponse> newer = await analyst.ListVersionsAsync(planId, cancellationToken, "?page=1&pageSize=1");
        PlanDiffResponse? diff = await analyst.GetFromJsonAsync<PlanDiffResponse>($"/api/plans/{planId}/versions/1/diff/2", cancellationToken);
        PlanDiffResponse? reversed = await analyst.GetFromJsonAsync<PlanDiffResponse>($"/api/plans/{planId}/versions/2/diff/1", cancellationToken);
        bool isCurrent = await client.IsLatestVersionCurrentAsync(scenario, planId, cancellationToken);
        string first = $"1 Publication {Planner}: +{a.Id}@22:00 +{b.Id}@23:00 =0";
        string second = $"2 ManualChange {Planner}: +{c.Id}@00:30 ~{b.Id}@23:00>23:30 =1";

        //Assert
        await Assert.That(changed.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(versions.Total).IsEqualTo(2);
        await Assert.That(versions.Items[0].Describe()).IsEqualTo(second);
        await Assert.That(versions.Items[1].Describe()).IsEqualTo(first);
        await Assert.That(newer.Items.Single().Describe()).IsEqualTo(second);
        await Assert.That(older.Items.Single().Describe()).IsEqualTo(first);
        await Assert.That(diff!.Describe()).IsEqualTo($"+{c.Id}@00:30 ~{b.Id}@23:00>23:30 =1");
        await Assert.That(reversed!.Describe()).IsEqualTo($"-{c.Id}@00:30 ~{b.Id}@23:30>23:00 =1");
        await Assert.That(isCurrent).IsTrue();
    }

    [Test]
    public async Task Change_CreatesNoVersion_WhenItFailsOrChangesNothing(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock block = scenario.Block();
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, block);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        Guid planId = await client.PublishDraftAsync(scenario, cancellationToken);
        object same = new { move = new[] { new { obId = block.Id, start = PlanScenario.Dusk } } };
        object outside = new { move = new[] { new { obId = block.Id, start = PlanScenario.Dusk.AddHours(5) } } };

        //Act
        using HttpResponseMessage unchanged = await client.ChangeAsync(planId, same, cancellationToken);
        using HttpResponseMessage rejected = await client.ChangeAsync(planId, outside, cancellationToken);
        PageResponse<PlanVersionResponse> versions = await client.ListVersionsAsync(planId, cancellationToken);

        //Assert
        await Assert.That(unchanged.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(rejected.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(versions.Total).IsEqualTo(1);
    }

    [Test]
    public async Task Too_CreatesVersion(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock block = scenario.Block();
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, block);
        using HttpClient client = thisFactory.CreateAuthenticatedClient(Planner);
        Guid planId = await client.PublishDraftAsync(scenario, cancellationToken);

        //Act
        TooResponse too = await scenario.CreateTooAsync(client, windowStart: 0, deadline: 60, cancellationToken);
        PlanVersionResponse version = await client.LatestVersionAsync(planId, cancellationToken);
        bool isCurrent = await client.IsLatestVersionCurrentAsync(scenario, planId, cancellationToken);

        //Assert
        await Assert.That(version.Describe()).IsEqualTo($"2 Opportunity {Planner}: +{too.ObId}@22:00 ~{block.Id}@22:00>23:00 =0");
        await Assert.That(isCurrent).IsTrue();
    }

    [Test]
    public async Task Withdrawal_CreatesVersion(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock withdrawn = scenario.Block();
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, withdrawn);
        ObservationBlock dependent = scenario.Block(predecessors: new Predecessor(withdrawn, LagMinutes: 0));
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, dependent);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        using HttpClient owner = thisFactory.CreateAuthenticatedClient(scenario.Owner, Roles.PrincipalInvestigator);
        Guid planId = await client.PublishDraftAsync(scenario, cancellationToken);

        //Act
        using HttpResponseMessage response = await owner.WithdrawAsync(withdrawn.Id, cancellationToken);
        PlanVersionResponse version = await client.LatestVersionAsync(planId, cancellationToken);
        bool isCurrent = await client.IsLatestVersionCurrentAsync(scenario, planId, cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(version.Describe()).IsEqualTo($"2 Withdrawal {scenario.Owner}: -{withdrawn.Id}@22:00 -{dependent.Id}@23:00 =0");
        await Assert.That(isCurrent).IsTrue();
    }

    [Test]
    public async Task Versions_AreNotFound_ForDraftAndUnknownNumbers(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        using HttpClient client = thisFactory.CreateAuthenticatedClient();
        PlanResponse draft = await scenario.BuildDraftAsync(client, cancellationToken);

        //Act
        using HttpResponseMessage ofDraft = await client.GetAsync(
            requestUri: new Uri($"/api/plans/{draft.PlanId}/versions", UriKind.Relative),
            cancellationToken: cancellationToken
        );
        using HttpResponseMessage published = await client.PublishAsync(draft.PlanId, idempotencyKey: null, cancellationToken);
        using HttpResponseMessage unknown = await client.GetAsync(
            requestUri: new Uri($"/api/plans/{draft.PlanId}/versions/2", UriKind.Relative),
            cancellationToken: cancellationToken
        );
        using HttpResponseMessage unknownDiff = await client.GetAsync(
            requestUri: new Uri($"/api/plans/{draft.PlanId}/versions/1/diff/2", UriKind.Relative),
            cancellationToken: cancellationToken
        );
        string? draftCode = await ofDraft.ReadCodeAsync(cancellationToken);
        string? unknownCode = await unknown.ReadCodeAsync(cancellationToken);
        string? diffCode = await unknownDiff.ReadCodeAsync(cancellationToken);

        //Assert
        await Assert.That(published.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(draftCode).IsEqualTo(PlanCodes.NotFound);
        await Assert.That(unknownCode).IsEqualTo(PlanCodes.VersionNotFound);
        await Assert.That(diffCode).IsEqualTo(PlanCodes.VersionNotFound);
    }
    #endregion
}