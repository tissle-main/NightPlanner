using System.Net;
using System.Net.Http.Json;
using NightPlanner.Api.Features.NightConfigurations;
using NightPlanner.Api.Features.Plans;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Api.IntegrationTests.Plans;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;

namespace NightPlanner.Api.IntegrationTests.NightConfigurations;

[ClassDataSource<ApiFactory>(Shared = SharedType.PerTestSession)]
public sealed class ChangeConfigurationTests(ApiFactory thisFactory)
{
    private HttpClient CreateOperator()
    {
        return thisFactory.CreateAuthenticatedClient(role: Roles.Operator);
    }

    [Test]
    public async Task Change_MovesInstalledInstrumentAndAddsAnother(CancellationToken cancellationToken)
    {
        //Arrange
        ConfigurationScenario scenario = await ConfigurationScenario.CreateAsync(thisFactory, cancellationToken);
        using HttpClient client = CreateOperator();
        string before = await scenario.ReadAsync(client, cancellationToken);

        //Act
        (int, int) movedCamera = (scenario.SecondTelescopeId, scenario.Plan.InstrumentId);
        (int, int) addedSpare = (scenario.Plan.TelescopeId, scenario.SpareInstrumentId);
        using HttpResponseMessage response = await scenario.ChangeAsync(client, cancellationToken, movedCamera, addedSpare);
        string after = await scenario.ReadAsync(client, cancellationToken);
        using HttpResponseMessage cleared = await scenario.ChangeAsync(client, cancellationToken);
        string empty = await scenario.ReadAsync(client, cancellationToken);

        //Assert
        await Assert.That(before).IsEqualTo("camera@T1");
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(after).IsEqualTo("spare@T1 camera@T2");
        await Assert.That(cleared.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(empty).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Change_IsRejected_WhenPublishedPlanUsesRemovedInstrument(CancellationToken cancellationToken)
    {
        //Arrange
        ConfigurationScenario scenario = await ConfigurationScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock block = scenario.Plan.Block();
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, block);
        using HttpClient planner = thisFactory.CreateAuthenticatedClient();
        PlanResponse draft = await scenario.Plan.BuildDraftAsync(planner, cancellationToken);
        using HttpResponseMessage published = await planner.PublishAsync(draft.PlanId, idempotencyKey: null, cancellationToken);
        using HttpClient client = CreateOperator();
        (int, int) movedCamera = (scenario.SecondTelescopeId, scenario.Plan.InstrumentId);
        (int, int) keptCamera = (scenario.Plan.TelescopeId, scenario.Plan.InstrumentId);
        (int, int) addedSpare = (scenario.SecondTelescopeId, scenario.SpareInstrumentId);

        //Act: taking the camera away, moving it and leaving it where it is.
        using HttpResponseMessage removed = await scenario.ChangeAsync(client, cancellationToken);
        using HttpResponseMessage moved = await scenario.ChangeAsync(client, cancellationToken, movedCamera);
        string untouched = await scenario.ReadAsync(client, cancellationToken);
        using HttpResponseMessage extended = await scenario.ChangeAsync(client, cancellationToken, keptCamera, addedSpare);
        string changed = await scenario.ReadAsync(client, cancellationToken);

        //Assert
        await Assert.That(published.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(removed.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(await removed.ReadCodeAsync(cancellationToken)).IsEqualTo(ProblemResults.PlanConflictCode);
        await Assert.That(await removed.ReadViolationsAsync(cancellationToken)).IsEqualTo($"I5:{block.Id}");
        await Assert.That(moved.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(untouched).IsEqualTo("camera@T1");
        await Assert.That(extended.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(changed).IsEqualTo("camera@T1 spare@T2");
    }

    [Test]
    public async Task Change_AndPublication_CannotBothSucceed(CancellationToken cancellationToken)
    {
        //Arrange
        ConfigurationScenario scenario = await ConfigurationScenario.CreateAsync(thisFactory, cancellationToken);
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, scenario.Plan.Block());
        using HttpClient planner = thisFactory.CreateAuthenticatedClient();
        using HttpClient client = CreateOperator();
        PlanResponse draft = await scenario.Plan.BuildDraftAsync(planner, cancellationToken);

        //Act
        Task<HttpResponseMessage> publication = planner.PublishAsync(draft.PlanId, idempotencyKey: null, cancellationToken);
        Task<HttpResponseMessage> change = scenario.ChangeAsync(client, cancellationToken);
        using HttpResponseMessage published = await publication;
        using HttpResponseMessage changed = await change;
        string configuration = await scenario.ReadAsync(client, cancellationToken);
        PlanResponse? plan = await planner.GetFromJsonAsync<PlanResponse>(new Uri($"/api/plans/{draft.PlanId}", UriKind.Relative), cancellationToken);

        //Assert
        HttpStatusCode[] statuses = [published.StatusCode, changed.StatusCode];
        await Assert.That(statuses.Order()).IsEquivalentTo([HttpStatusCode.OK, HttpStatusCode.Conflict]);
        await Assert.That(plan?.Status == nameof(NightPlanStatus.Published)).IsEqualTo(configuration == "camera@T1");
    }

    [Test]
    public async Task Change_RejectsWrongConfiguration_AndKeepsCurrentOne(CancellationToken cancellationToken)
    {
        //Arrange
        ConfigurationScenario scenario = await ConfigurationScenario.CreateAsync(thisFactory, cancellationToken);
        PlanScenario other = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        using HttpClient client = CreateOperator();
        int first = scenario.Plan.TelescopeId;
        int second = scenario.SecondTelescopeId;
        int camera = scenario.Plan.InstrumentId;
        int spare = scenario.SpareInstrumentId;

        //Act
        using HttpResponseMessage tooMany = await scenario.ChangeAsync(client, cancellationToken, (first, camera), (first, spare));
        using HttpResponseMessage twice = await scenario.ChangeAsync(client, cancellationToken, (first, camera), (second, camera));
        using HttpResponseMessage unknown = await scenario.ChangeAsync(client, cancellationToken, (first, int.MaxValue));
        using HttpResponseMessage foreign = await scenario.ChangeAsync(client, cancellationToken, (other.TelescopeId, other.InstrumentId));
        using HttpResponseMessage missing = await client.PutAsJsonAsync(scenario.Path, new { }, cancellationToken);
        string configuration = await scenario.ReadAsync(client, cancellationToken);

        //Assert
        await Assert.That(tooMany.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(await tooMany.ReadCodeAsync(cancellationToken)).IsEqualTo(ErrorCodes.TelescopePortsExhausted);
        await Assert.That(twice.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(unknown.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(await unknown.ReadCodeAsync(cancellationToken)).IsEqualTo(ProblemResults.ValidationFailedCode);
        await Assert.That(await foreign.ReadCodeAsync(cancellationToken)).IsEqualTo(ErrorCodes.TelescopeOtherSite);
        await Assert.That(missing.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(configuration).IsEqualTo("camera@T1");
    }

    [Test]
    public async Task Change_IsRejected_ForEndedOrUnknownNight(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario past = await PlanScenario.CreateAsync(
            factory: thisFactory,
            cancellationToken: cancellationToken,
            dusk: new DateTimeOffset(2020, 3, 14, 22, 0, 0, TimeSpan.Zero)
        );
        using HttpClient client = CreateOperator();
        Uri ended = new(FormattableString.Invariant($"/api/sites/{past.SiteId}/nights/2020-03-14/configuration"), UriKind.Relative);
        Uri unknown = new(FormattableString.Invariant($"/api/sites/{past.SiteId}/nights/2020-03-15/configuration"), UriKind.Relative);
        NightConfigurationResponse body = new(past.SiteId, new DateOnly(2020, 3, 14), []);

        //Act
        using HttpResponseMessage endedResponse = await client.PutAsJsonAsync(ended, body, cancellationToken);
        using HttpResponseMessage unknownResponse = await client.PutAsJsonAsync(unknown, body, cancellationToken);

        //Assert
        await Assert.That(endedResponse.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(await endedResponse.ReadCodeAsync(cancellationToken)).IsEqualTo(ErrorCodes.NightEnded);
        await Assert.That(unknownResponse.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    [Arguments(Roles.Planner)]
    [Arguments(Roles.PrincipalInvestigator)]
    [Arguments(Roles.Analyst)]
    public async Task Change_IsForbidden_ForOtherRoles(string role, CancellationToken cancellationToken)
    {
        //Arrange
        ConfigurationScenario scenario = await ConfigurationScenario.CreateAsync(thisFactory, cancellationToken);
        using HttpClient client = thisFactory.CreateAuthenticatedClient(role: role);

        //Act
        using HttpResponseMessage response = await scenario.ChangeAsync(client, cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
    }
}