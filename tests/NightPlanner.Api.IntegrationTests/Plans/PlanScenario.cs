using System.Globalization;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NightPlanner.Api.Features.Plans;
using NightPlanner.Api.Features.TargetsOfOpportunity;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Programs;
using NightPlanner.Domain.Sites;
using NightPlanner.Domain.Targets;
using NightPlanner.Domain.Weather;

namespace NightPlanner.Api.IntegrationTests.Plans;

internal sealed record PlanScenario(
    int SiteId,
    int NightId,
    int TelescopeId,
    int InstrumentId,
    int TargetId,
    int ProgramId,
    string Owner,
    string Capability
)
{
    #region Static
    public const string Date = "2099-03-14";
    public const int AllocatedMinutes = 600;

    public static readonly DateTimeOffset Dusk = new(2099, 3, 14, 22, 0, 0, TimeSpan.Zero);

    public static async Task<PlanScenario> CreateAsync(
        ApiFactory factory,
        CancellationToken cancellationToken,
        DateTimeOffset? dusk = null,
        string? sharedCapability = null
    )
    {
        //The capability is unique, so the planner does not see the blocks of other tests.
        string suffix = Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture);
        string capability = sharedCapability ?? $"camera-{suffix}";

        //The default night is far in the future, so that the tests do not depend on the current date.
        DateTimeOffset start = dusk ?? Dusk;
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Site site = new($"Site {suffix}", "UTC");
        db.Sites.Add(site);
        await db.SaveChangesAsync(cancellationToken);

        Telescope telescope = new(site.Id, "T1", changeOverMinutes: 15, slewRateDegPerMin: 10d, settleMinutes: 2, ports: 1);
        Target target = new($"Target {suffix}", rightAscensionDeg: 10d, declinationDeg: 20d);
        ScienceProgram program = new($"Program {suffix}", ProgramCategory.A, $"pi-{suffix}", AllocatedMinutes);
        db.AddRange(telescope, target, program);
        await db.SaveChangesAsync(cancellationToken);

        Instrument instrument = new(site.Id, $"CAM {suffix}", [capability]);
        instrument.AllowOn(telescope);
        db.Instruments.Add(instrument);
        await db.SaveChangesAsync(cancellationToken);

        Night night = new(site, start, start.AddHours(4));
        night.Install(instrument, telescope);
        db.Nights.Add(night);
        await db.SaveChangesAsync(cancellationToken);

        db.VisibilityWindows.Add(new VisibilityWindow(target.Id, night.Id, start, start.AddHours(4)));
        IEnumerable<WeatherForecastHour> hours = Enumerable.Range(0, 4).Select(
            h => new WeatherForecastHour(site.Id, start.AddHours(h), cloudCover: 10m, seeing: 0.8m, humidity: 40m, windSpeed: 5m)
        );
        db.WeatherForecastHours.AddRange(hours);
        await db.SaveChangesAsync(cancellationToken);
        return new PlanScenario(
            SiteId: site.Id,
            NightId: night.Id,
            TelescopeId: telescope.Id,
            InstrumentId: instrument.Id,
            TargetId: target.Id,
            ProgramId: program.Id,
            Owner: program.PrincipalInvestigatorId,
            Capability: capability
        );
    }
    public static async Task<int> AddDistantTargetAsync(ApiFactory factory, PlanScenario scenario, CancellationToken cancellationToken)
    {
        //Example 7 of the specification: the telescope needs 5 minutes to turn to it from the target of the scenario.
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Target target = new($"Distant {scenario.TargetId}", rightAscensionDeg: 40d, declinationDeg: 20d);
        db.Targets.Add(target);
        await db.SaveChangesAsync(cancellationToken);
        db.VisibilityWindows.Add(new VisibilityWindow(target.Id, scenario.NightId, Dusk, Dusk.AddHours(4)));
        await db.SaveChangesAsync(cancellationToken);
        return target.Id;
    }
    public static async Task StoreAsync(ApiFactory factory, CancellationToken cancellationToken, params ObservationBlock[] blocks)
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        foreach(ObservationBlock block in blocks)
        {
            //One by one, so that the identifiers follow the order of the list.
            db.ObservationBlocks.Add(block);
            await db.SaveChangesAsync(cancellationToken);
        }
    }
    #endregion

    #region Instance
    public string PlansPath
    {
        get => string.Create(CultureInfo.InvariantCulture, $"/api/sites/{SiteId}/nights/{Date}/plans");
    }
    public string PublishedPlanPath
    {
        get => string.Create(CultureInfo.InvariantCulture, $"/api/sites/{SiteId}/nights/{Date}/plan");
    }

    public ObservationBlock Block(int durationMinutes = 60, decimal maxCloudCover = 30m, params Predecessor[] predecessors)
    {
        ObservationBlock block = new(
            programId: ProgramId,
            targetId: TargetId,
            durationMinutes: durationMinutes,
            requiredCapabilities: [Capability],
            maxCloudCover: maxCloudCover,
            maxSeeing: 1.2m,
            earliestStart: null,
            latestStart: null,
            submittedAt: Dusk.AddHours(-10)
        );
        block.ReplaceDependencies(predecessors);
        return block;
    }
    public async Task<PlanResponse> BuildDraftAsync(HttpClient client, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await client.PostAsync(new Uri(PlansPath, UriKind.Relative), content: null, cancellationToken);
        response.EnsureSuccessStatusCode();
        PlanResponse? plan = await response.Content.ReadFromJsonAsync<PlanResponse>(cancellationToken);
        return plan ?? throw new InvalidOperationException("The draft is empty.");
    }
    public async Task<TooResponse> CreateTooAsync(HttpClient client, int windowStart, int deadline, CancellationToken cancellationToken)
    {
        CreateTooRequest request = new(
            TargetId: TargetId,
            DurationMinutes: 60,
            RequiredCapabilities: [Capability],
            MaxCloudCover: 30m,
            MaxSeeing: 1.2m,
            WindowStart: Dusk.AddMinutes(windowStart),
            Deadline: Dusk.AddMinutes(deadline)
        );
        Uri uri = new(FormattableString.Invariant($"/api/sites/{SiteId}/too"), UriKind.Relative);
        using HttpResponseMessage response = await client.PostAsJsonAsync(uri, request, cancellationToken);
        response.EnsureSuccessStatusCode();
        TooResponse? created = await response.Content.ReadFromJsonAsync<TooResponse>(cancellationToken);
        return created ?? throw new InvalidOperationException("The target of opportunity is empty.");
    }
    public async Task<int> ReservedMinutesAsync(ApiFactory factory, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        ScienceProgram program = await db.Programs.AsNoTracking().SingleAsync(p => p.Id == ProgramId, cancellationToken);
        return program.ReservedMinutes;
    }
    public async Task PublishEmptyPlanAsync(ApiFactory factory, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        NightPlan plan = new(NightId, Dusk.AddDays(-1));
        plan.Publish(Dusk.AddDays(-1));
        db.NightPlans.Add(plan);
        await db.SaveChangesAsync(cancellationToken);
    }
    #endregion
}