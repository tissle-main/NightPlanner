using System.Net;
using System.Net.Http.Json;
using NightPlanner.Api.Features.NightConfigurations.Propose;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Api.IntegrationTests.Jobs;
using NightPlanner.Api.IntegrationTests.Plans;
using NightPlanner.Domain.ObservationBlocks;

namespace NightPlanner.Api.IntegrationTests.NightConfigurations;

[ClassDataSource<PostgresContainer>(Shared = SharedType.PerTestSession)]
public sealed class ProposeConfigurationTests(PostgresContainer thisPostgres)
{
    #region Static
    private static readonly Uri ProposalPath = new($"/api/nights/{PlanScenario.Date}/configuration-proposal", UriKind.Relative);
    #endregion

    #region Instance
    private async Task<ApiFactory> StartApiAsync()
    {
        //A proposal covers all sites, so the sites of other tests must not be in the database.
        ApiFactory factory = new()
        {
            Postgres = thisPostgres,
            Database = JobRequests.NewDatabase(),
        };
        await factory.InitializeAsync();
        return factory;
    }

    [Test]
    public async Task Propose_CoversAllSites_AndCanBeConfirmed(CancellationToken cancellationToken)
    {
        //Arrange: the camera of the first site has no demand, the camera of the second one has two hours of it.
        await using ApiFactory factory = await StartApiAsync();
        ConfigurationScenario first = await ConfigurationScenario.CreateAsync(factory, cancellationToken);
        PlanScenario second = await PlanScenario.CreateAsync(factory, cancellationToken);
        ObservationBlock spare = new(
            programId: first.Plan.ProgramId,
            targetId: first.Plan.TargetId,
            durationMinutes: 60,
            requiredCapabilities: [$"spare-{first.Plan.InstrumentId}"],
            maxCloudCover: 0m,
            maxSeeing: 0.1m,
            earliestStart: null,
            latestStart: null,
            submittedAt: PlanScenario.Dusk
        );
        await PlanScenario.StoreAsync(factory, cancellationToken, spare, second.Block(), second.Block());
        using HttpClient client = factory.CreateAuthenticatedClient(role: Roles.Operator);

        //Act
        using HttpResponseMessage response = await client.PostAsync(ProposalPath, content: null, cancellationToken);
        ConfigurationProposalResponse? proposal = await response.Content.ReadFromJsonAsync<ConfigurationProposalResponse>(cancellationToken);
        string unchanged = await first.ReadAsync(client, cancellationToken);
        ProposedInstallationResponse proposed = proposal!.Sites[0].Installations.Single();
        using HttpResponseMessage confirmed = await first.ChangeAsync(client, cancellationToken, (proposed.TelescopeId, proposed.InstrumentId));
        string configuration = await first.ReadAsync(client, cancellationToken);

        //Assert: category A without waiting is worth 100 for an hour, and the weather does not matter.
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(proposal.Sites.Select(s => s.SiteId)).IsEquivalentTo([first.Plan.SiteId, second.SiteId]);
        await Assert.That((proposed.InstrumentId, proposed.Value)).IsEqualTo((first.SpareInstrumentId, 100m));
        ProposedInstallationResponse expected = new(second.TelescopeId, second.InstrumentId, 200m);
        await Assert.That(proposal.Sites[1].Installations.Single()).IsEqualTo(expected);
        await Assert.That(proposal.TotalValue).IsEqualTo(300m);
        await Assert.That(unchanged).IsEqualTo("camera@T1");
        await Assert.That(confirmed.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(configuration).StartsWith("spare@");
    }

    [Test]
    public async Task Propose_IsRejected_ForUnknownNightAndOtherRoles(CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await StartApiAsync();
        using HttpClient planner = factory.CreateAuthenticatedClient();
        using HttpClient analyst = factory.CreateAuthenticatedClient(role: Roles.Analyst);

        //Act
        using HttpResponseMessage unknown = await planner.PostAsync(ProposalPath, content: null, cancellationToken);
        using HttpResponseMessage forbidden = await analyst.PostAsync(ProposalPath, content: null, cancellationToken);

        //Assert
        await Assert.That(unknown.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(forbidden.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
    }
    #endregion
}