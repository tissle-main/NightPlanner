using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NightPlanner.Api.Features.Plans;
using NightPlanner.Api.Features.Plans.BuildNightDrafts;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Api.IntegrationTests.Jobs;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;

namespace NightPlanner.Api.IntegrationTests.Plans;

[ClassDataSource<PostgresContainer>(Shared = SharedType.PerTestSession)]
public sealed class BuildNightDraftsTests(PostgresContainer thisPostgres)
{
    #region Static
    private static readonly Uri PlansPath = new($"/api/nights/{PlanScenario.Date}/plans", UriKind.Relative);

    private static ObservationBlock BlockFor(PlanScenario owner, PlanScenario site, int durationMinutes)
    {
        return new ObservationBlock(
            programId: owner.ProgramId,
            targetId: site.TargetId,
            durationMinutes: durationMinutes,
            requiredCapabilities: [site.Capability],
            maxCloudCover: 30m,
            maxSeeing: 1.2m,
            earliestStart: null,
            latestStart: null,
            submittedAt: PlanScenario.Dusk.AddHours(-10)
        );
    }
    private static async Task<int> CountPlansAsync(ApiFactory factory, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.NightPlans.CountAsync(cancellationToken);
    }
    #endregion

    #region Instance
    private async Task<ApiFactory> StartApiAsync()
    {
        //The drafts are built for all sites, so the sites of other tests must not be in the database.
        ApiFactory factory = new()
        {
            Postgres = thisPostgres,
            Database = JobRequests.NewDatabase(),
        };
        await factory.InitializeAsync();
        return factory;
    }

    [Test]
    public async Task Build_SharesQuota_SoThatAllDraftsCanBePublished(CancellationToken cancellationToken)
    {
        //Arrange: a program has 600 minutes, and each of three sites could take 240 of them.
        await using ApiFactory factory = await StartApiAsync();
        PlanScenario owner = await PlanScenario.CreateAsync(factory, cancellationToken);
        PlanScenario second = await PlanScenario.CreateAsync(factory, cancellationToken);
        PlanScenario third = await PlanScenario.CreateAsync(factory, cancellationToken);
        PlanScenario[] sites = [owner, second, third];
        ObservationBlock[] blocks = sites.SelectMany(s => Enumerable.Range(0, 4).Select(_ => BlockFor(owner, s, durationMinutes: 60))).ToArray();
        await PlanScenario.StoreAsync(factory, cancellationToken, blocks);
        using HttpClient client = factory.CreateAuthenticatedClient();

        //Act
        using HttpResponseMessage response = await client.PostAsync(PlansPath, content: null, cancellationToken);
        NightDraftsResponse? drafts = await response.Content.ReadFromJsonAsync<NightDraftsResponse>(cancellationToken);
        IEnumerable<Task<HttpResponseMessage>> publications = drafts!.Plans.Select(
            p => client.PublishAsync(p.PlanId, idempotencyKey: null, cancellationToken)
        );
        HttpResponseMessage[] published = await Task.WhenAll(publications);
        int reserved = await owner.ReservedMinutesAsync(factory, cancellationToken);

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(drafts.Plans.Select(p => p.SiteId)).IsEquivalentTo(sites.Select(s => s.SiteId));
        await Assert.That(drafts.Plans.Sum(p => p.Assignments.Count)).IsEqualTo(10);
        await Assert.That(drafts.Plans.Sum(p => p.Unscheduled.CountsByReason.GetValueOrDefault("QUOTA_EXCEEDED"))).IsEqualTo(2);
        await Assert.That(drafts.PlanValue).IsEqualTo(drafts.Plans.Sum(p => p.PlanValue));
        await Assert.That(published.All(p => p.StatusCode == HttpStatusCode.OK)).IsTrue();
        await Assert.That(reserved).IsEqualTo(PlanScenario.AllocatedMinutes);
    }

    [Test]
    public async Task Build_SkipsSitesThatCannotBePlanned(CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await StartApiAsync();
        PlanScenario open = await PlanScenario.CreateAsync(factory, cancellationToken);
        PlanScenario published = await PlanScenario.CreateAsync(factory, cancellationToken);
        PlanScenario otherNight = await PlanScenario.CreateAsync(factory, cancellationToken, dusk: PlanScenario.Dusk.AddDays(1));
        await published.PublishEmptyPlanAsync(factory, cancellationToken);
        await PlanScenario.StoreAsync(factory, cancellationToken, open.Block());
        using HttpClient client = factory.CreateAuthenticatedClient();

        //Act
        using HttpResponseMessage response = await client.PostAsync(
            requestUri: new Uri($"{PlansPath}?strategy=local-search&optimizeOrder=true", UriKind.Relative),
            content: null,
            cancellationToken: cancellationToken
        );
        NightDraftsResponse? drafts = await response.Content.ReadFromJsonAsync<NightDraftsResponse>(cancellationToken);
        PlanResponse plan = drafts!.Plans.Single();

        //Assert
        await Assert.That((plan.SiteId, plan.Status, plan.Strategy)).IsEqualTo((open.SiteId, nameof(NightPlanStatus.Draft), "local-search"));
        await Assert.That(plan.Assignments.Count).IsEqualTo(1);
        await Assert.That(plan.Optimization).IsNotNull();
        SkippedSiteResponse[] expected =
        [
            new(published.SiteId, PlanCodes.NightAlreadyPublished),
            new(otherNight.SiteId, PlanCodes.NightNotFound),
        ];
        await Assert.That(drafts.Skipped).IsEquivalentTo(expected);
    }

    [Test]
    public async Task Build_IsRejected_WhenNothingCanBePlanned(CancellationToken cancellationToken)
    {
        //Arrange
        await using ApiFactory factory = await StartApiAsync();
        PlanScenario published = await PlanScenario.CreateAsync(factory, cancellationToken);
        await published.PublishEmptyPlanAsync(factory, cancellationToken);
        int plansBefore = await CountPlansAsync(factory, cancellationToken);
        using HttpClient planner = factory.CreateAuthenticatedClient();
        using HttpClient analyst = factory.CreateAuthenticatedClient(role: Roles.Analyst);

        //Act
        using HttpResponseMessage allPublished = await planner.PostAsync(PlansPath, content: null, cancellationToken);
        using HttpResponseMessage unknown = await planner.PostAsync(
            requestUri: new Uri("/api/nights/2098-01-01/plans", UriKind.Relative),
            content: null,
            cancellationToken: cancellationToken
        );
        using HttpResponseMessage strategy = await planner.PostAsync(
            requestUri: new Uri($"{PlansPath}?strategy=magic", UriKind.Relative),
            content: null,
            cancellationToken: cancellationToken
        );
        using HttpResponseMessage forbidden = await analyst.PostAsync(PlansPath, content: null, cancellationToken);
        int plansAfter = await CountPlansAsync(factory, cancellationToken);

        //Assert
        await Assert.That(await allPublished.ReadCodeAsync(cancellationToken)).IsEqualTo(PlanCodes.NoOpenNights);
        await Assert.That(unknown.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(await strategy.ReadCodeAsync(cancellationToken)).IsEqualTo(PlanCodes.StrategyUnknown);
        await Assert.That(forbidden.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(plansAfter).IsEqualTo(plansBefore);
    }
    #endregion
}