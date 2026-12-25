using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NightPlanner.Api.Features.MoonData;
using NightPlanner.Api.Features.Plans;
using NightPlanner.Api.Features.Sites;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Api.IntegrationTests.Plans;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Moon;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;

namespace NightPlanner.Api.IntegrationTests.MoonData;

[ClassDataSource<ApiFactory>(Shared = SharedType.PerTestSession)]
public sealed class MoonDataTests(ApiFactory thisFactory)
{
    #region Static
    private static MoonDataHour Hour(int index, bool up = true, decimal illumination = 10m, double declination = 80d)
    {
        return new MoonDataHour(PlanScenario.Dusk.AddHours(index), up, illumination, RightAscensionDeg: 10d, declination);
    }
    private static Task<HttpResponseMessage> SubmitAsync(
        HttpClient client,
        int siteId,
        CancellationToken cancellationToken,
        params MoonDataHour[] hours
    )
    {
        Uri uri = new(FormattableString.Invariant($"/api/sites/{siteId}/moon-data"), UriKind.Relative);
        return client.PostAsJsonAsync(uri, new SubmitMoonDataRequest(hours), cancellationToken);
    }
    private static ObservationBlock LimitedBlock(PlanScenario scenario)
    {
        return new ObservationBlock(
            programId: scenario.ProgramId,
            targetId: scenario.TargetId,
            durationMinutes: 60,
            requiredCapabilities: [scenario.Capability],
            maxCloudCover: 30m,
            maxSeeing: 1.2m,
            earliestStart: null,
            latestStart: null,
            submittedAt: PlanScenario.Dusk.AddHours(-10),
            maxMoonIllumination: 40m,
            minMoonDistanceDeg: 30d
        );
    }
    #endregion

    #region Instance
    private async Task<List<MoonHour>> LoadAsync(int siteId, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = thisFactory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.MoonHours.AsNoTracking().Where(m => m.SiteId == siteId).OrderBy(m => m.Start).ToListAsync(cancellationToken);
    }

    [Test]
    public async Task Submit_AddsAndReplacesHours(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        using HttpClient client = thisFactory.CreateAuthenticatedClient(role: Roles.Operator);

        //Act
        using HttpResponseMessage first = await SubmitAsync(client, scenario.SiteId, cancellationToken, Hour(0), Hour(1));
        using HttpResponseMessage second = await SubmitAsync(client, scenario.SiteId, cancellationToken, Hour(1, illumination: 90m), Hour(2));
        MoonDataResponse? stored = await second.Content.ReadFromJsonAsync<MoonDataResponse>(cancellationToken);
        List<MoonHour> hours = await LoadAsync(scenario.SiteId, cancellationToken);

        //Assert
        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(stored).IsEqualTo(new MoonDataResponse(scenario.SiteId, Added: 1, Replaced: 1));
        await Assert.That(string.Join(' ', hours.Select(h => FormattableString.Invariant($"{h.Illumination:0}")))).IsEqualTo("10 90 10");
    }

    [Test]
    public async Task Submit_StoresOneRowPerHour_ForSimultaneousRequests(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        using HttpClient client = thisFactory.CreateAuthenticatedClient(role: Roles.Operator);

        //Act
        IEnumerable<Task<HttpResponseMessage>> requests = Enumerable.Range(0, 6).Select(
            _ => SubmitAsync(client, scenario.SiteId, cancellationToken, Hour(0), Hour(1))
        );
        HttpResponseMessage[] responses = await Task.WhenAll(requests);

        //Assert
        await Assert.That(responses.All(r => r.StatusCode == HttpStatusCode.OK)).IsTrue();
        await Assert.That((await LoadAsync(scenario.SiteId, cancellationToken)).Count).IsEqualTo(2);
    }

    [Test]
    public async Task Draft_PlacesLimitedBlock_OnlyInSuitableHours(CancellationToken cancellationToken)
    {
        //Arrange: no data for the first hour, a bright Moon in the second one, a close one in the third one.
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock block = LimitedBlock(scenario);
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, block);
        using HttpClient telescopeOperator = thisFactory.CreateAuthenticatedClient(role: Roles.Operator);
        using HttpClient planner = thisFactory.CreateAuthenticatedClient();

        //Act
        PlanResponse without = await scenario.BuildDraftAsync(planner, cancellationToken);
        using HttpResponseMessage submitted = await SubmitAsync(
            client: telescopeOperator,
            siteId: scenario.SiteId,
            cancellationToken: cancellationToken,
            hours: [Hour(1, illumination: 41m), Hour(2, declination: 49d), Hour(3, illumination: 40m, declination: 50d)]
        );
        PlanResponse with = await scenario.BuildDraftAsync(planner, cancellationToken);

        //Assert
        await Assert.That(without.Unscheduled.CountsByReason["MOON"]).IsEqualTo(1);
        await Assert.That(submitted.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(with.Assignments.Single().Start).IsEqualTo(PlanScenario.Dusk.AddHours(3));
    }

    [Test]
    public async Task Publish_IsRejected_WhenNewMoonDataForbidDraft(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        ObservationBlock block = LimitedBlock(scenario);
        await PlanScenario.StoreAsync(thisFactory, cancellationToken, block);
        using HttpClient telescopeOperator = thisFactory.CreateAuthenticatedClient(role: Roles.Operator);
        using HttpClient planner = thisFactory.CreateAuthenticatedClient();
        using HttpResponseMessage dark = await SubmitAsync(telescopeOperator, scenario.SiteId, cancellationToken, Hour(0));
        PlanResponse draft = await scenario.BuildDraftAsync(planner, cancellationToken);

        //Act
        using HttpResponseMessage bright = await SubmitAsync(telescopeOperator, scenario.SiteId, cancellationToken, Hour(0, illumination: 95m));
        using HttpResponseMessage published = await planner.PublishAsync(draft.PlanId, idempotencyKey: null, cancellationToken);

        //Assert
        await Assert.That(published.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(await published.ReadViolationsAsync(cancellationToken)).IsEqualTo($"I14:{block.Id}");
    }

    [Test]
    public async Task MoonLimits_AreStoredForSubmittedBlocksSeriesAndTargetsOfOpportunity(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        await scenario.PublishEmptyPlanAsync(thisFactory, cancellationToken);
        using HttpClient telescopeOperator = thisFactory.CreateAuthenticatedClient(role: Roles.Operator);
        using HttpClient planner = thisFactory.CreateAuthenticatedClient();
        using HttpClient investigator = thisFactory.CreateAuthenticatedClient(scenario.Owner, Roles.PrincipalInvestigator);
        using HttpResponseMessage moon = await SubmitAsync(
            client: telescopeOperator,
            siteId: scenario.SiteId,
            cancellationToken: cancellationToken,
            hours: [Hour(0, illumination: 90m), Hour(1, illumination: 90m), Hour(2), Hour(3)]
        );
        var block = new
        {
            clientKey = "a",
            scenario.TargetId,
            durationMinutes = 60,
            requiredCapabilities = new[] { scenario.Capability },
            maxCloudCover = 30,
            maxSeeing = 1.2,
            maxMoonIllumination = 40,
            minMoonDistanceDeg = 30,
        };
        object series = new
        {
            block.TargetId,
            block.durationMinutes,
            block.requiredCapabilities,
            block.maxCloudCover,
            block.maxSeeing,
            block.maxMoonIllumination,
            block.minMoonDistanceDeg,
            instances = 2,
            periodNights = 3,
            toleranceNights = 1,
            anchorNight = "2099-04-20",
        };
        object too = new
        {
            block.TargetId,
            block.durationMinutes,
            block.requiredCapabilities,
            block.maxCloudCover,
            block.maxSeeing,
            block.maxMoonIllumination,
            block.minMoonDistanceDeg,
            windowStart = PlanScenario.Dusk,
            deadline = PlanScenario.Dusk.AddHours(4),
        };
        string program = FormattableString.Invariant($"/api/programs/{scenario.ProgramId}");

        //Act
        using HttpResponseMessage submitted = await investigator.PostAsJsonAsync(
            requestUri: new Uri($"{program}/observation-blocks", UriKind.Relative),
            value: new { observationBlocks = new[] { block } },
            cancellationToken: cancellationToken
        );
        using HttpResponseMessage repeated = await investigator.PostAsJsonAsync(
            requestUri: new Uri($"{program}/series", UriKind.Relative),
            value: series,
            cancellationToken: cancellationToken
        );
        using HttpResponseMessage urgent = await planner.PostAsJsonAsync(
            requestUri: new Uri(FormattableString.Invariant($"/api/sites/{scenario.SiteId}/too"), UriKind.Relative),
            value: too,
            cancellationToken: cancellationToken
        );
        await using AsyncServiceScope scope = thisFactory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        IQueryable<ObservationBlock> ofTarget = db.ObservationBlocks.AsNoTracking().Where(o => o.TargetId == scenario.TargetId);
        List<ObservationBlock> stored = await ofTarget.ToListAsync(cancellationToken);
        IQueryable<Assignment> planned = db.NightPlans.SelectMany(p => p.Assignments).Where(a => a.TelescopeId == scenario.TelescopeId);
        DateTimeOffset start = await planned.Select(a => a.Start).SingleAsync(cancellationToken);

        //Assert
        await Assert.That(submitted.IsSuccessStatusCode).IsTrue();
        await Assert.That(repeated.IsSuccessStatusCode).IsTrue();
        await Assert.That(urgent.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(stored.Count).IsEqualTo(4);
        await Assert.That(stored.All(b => b.MaxMoonIllumination == 40m && b.MinMoonDistanceDeg is 30d)).IsTrue();
        await Assert.That(start).IsEqualTo(PlanScenario.Dusk.AddHours(2));
    }

    [Test]
    public async Task Submit_RejectsInvalidData(CancellationToken cancellationToken)
    {
        //Arrange
        PlanScenario scenario = await PlanScenario.CreateAsync(thisFactory, cancellationToken);
        using HttpClient client = thisFactory.CreateAuthenticatedClient(role: Roles.Operator);
        MoonDataHour incomplete = Hour(0) with
        {
            MoonUp = null,
        };

        //Act
        using HttpResponseMessage empty = await SubmitAsync(client, scenario.SiteId, cancellationToken);
        using HttpResponseMessage missing = await SubmitAsync(client, scenario.SiteId, cancellationToken, incomplete);
        using HttpResponseMessage duplicate = await SubmitAsync(client, scenario.SiteId, cancellationToken, Hour(0), Hour(0));
        using HttpResponseMessage tooBright = await SubmitAsync(client, scenario.SiteId, cancellationToken, Hour(0), Hour(1, illumination: 101m));
        using HttpResponseMessage unknown = await SubmitAsync(client, int.MaxValue, cancellationToken, Hour(0));

        //Assert
        foreach(HttpResponseMessage response in (HttpResponseMessage[])[empty, missing, duplicate, tooBright])
        {
            await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        }
        await Assert.That(await LoadAsync(scenario.SiteId, cancellationToken)).IsEmpty();
        await Assert.That(unknown.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(await unknown.ReadCodeAsync(cancellationToken)).IsEqualTo(SitesEndpoints.SiteNotFoundCode);
    }

    [Test]
    [Arguments(Roles.Planner)]
    [Arguments(Roles.PrincipalInvestigator)]
    [Arguments(Roles.Analyst)]
    public async Task Submit_IsForbidden_ForOtherRoles(string role, CancellationToken cancellationToken)
    {
        //Arrange
        using HttpClient client = thisFactory.CreateAuthenticatedClient("user", role);

        //Act
        using HttpResponseMessage response = await SubmitAsync(client, int.MaxValue, cancellationToken, Hour(0));

        //Assert
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
    }
    #endregion
}