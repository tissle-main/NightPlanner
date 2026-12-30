using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NightPlanner.Api.Infrastructure.Observability;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.Plans;
using NightPlanner.Planning.Consortium;

namespace NightPlanner.Api.Features.Plans.BuildNightDrafts;

/// <summary>Builds and saves consistent drafts for all the sites that can still be planned.</summary>
/// <param name="thisDb">Database of the application.</param>
/// <param name="thisLoader">Loader of the planning data.</param>
/// <param name="thisWriter">Saves the drafts.</param>
/// <param name="thisMetrics">Metrics of the planning.</param>
/// <param name="thisTimeProvider">Source of the current time.</param>
/// <param name="thisLogger">Logger to write to.</param>
internal sealed partial class BuildNightDraftsHandler(
    AppDbContext thisDb,
    PlanningSnapshotLoader thisLoader,
    DraftWriter thisWriter,
    PlanningMetrics thisMetrics,
    TimeProvider thisTimeProvider,
    ILogger<BuildNightDraftsHandler> thisLogger
)
{
    #region Static
    /// <summary>Logs the size, value and timing of the drafts.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="nightDate">Date of the night.</param>
    /// <param name="strategy">Name of the planning strategy.</param>
    /// <param name="orderOptimized">Whether the order of observations was optimized.</param>
    /// <param name="drafts">Number of drafts.</param>
    /// <param name="assigned">Number of planned blocks.</param>
    /// <param name="planValue">Value of the plan.</param>
    /// <param name="elapsedMs">Time taken, in milliseconds.</param>
    /// <param name="skipped">Number of skipped sites.</param>
    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Built {Drafts} drafts for the night of {NightDate} with {Strategy}, order optimized: {OrderOptimized}: "
            + "{Assigned} assigned, value {PlanValue}, {ElapsedMs} ms, {Skipped} sites skipped"
    )]
    private static partial void LogBuilt(
        ILogger logger,
        DateOnly nightDate,
        string strategy,
        bool orderOptimized,
        int drafts,
        int assigned,
        decimal planValue,
        double elapsedMs,
        int skipped
    );

    /// <summary>Returns the code of the reason why the night cannot be planned, or null.</summary>
    /// <param name="night">Night to check; null when the site has none on this date.</param>
    /// <param name="published">Identifiers of the nights that have a published plan.</param>
    /// <param name="now">Current time, UTC.</param>
    /// <returns>The code of the reason why the night cannot be planned, or null.</returns>
    private static string? FindObstacle(Night? night, HashSet<int> published, DateTimeOffset now)
    {
        if(night is null)
        {
            return PlanCodes.NightNotFound;
        }
        if(now >= night.End)
        {
            return ErrorCodes.NightEnded;
        }
        return published.Contains(night.Id) ? PlanCodes.NightAlreadyPublished : null;
    }
    #endregion

    #region Instance
    /// <summary>Separates the nights that can be planned from the skipped sites.</summary>
    /// <param name="date">Date of the night.</param>
    /// <param name="now">Current time, UTC.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The nights to plan and the sites without a draft.</returns>
    private async Task<(List<Night> Open, List<SkippedSiteResponse> Skipped)> FindNightsAsync(
        DateOnly date,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        int[] siteIds = await thisDb.Sites.OrderBy(s => s.Id).Select(s => s.Id).ToArrayAsync(cancellationToken);
        IQueryable<Night> requested = thisDb.Nights.AsNoTracking().Where(n => n.Date == date);
        Dictionary<int, Night> nights = await requested.ToDictionaryAsync(n => n.SiteId, cancellationToken);
        int[] nightIds = nights.Values.Select(n => n.Id).ToArray();
        IQueryable<NightPlan> plans = thisDb.NightPlans.Where(p => nightIds.Contains(p.NightId) && p.Status == NightPlanStatus.Published);
        HashSet<int> published = await plans.Select(p => p.NightId).ToHashSetAsync(cancellationToken);

        List<Night> open = [];
        List<SkippedSiteResponse> skipped = [];
        foreach(int siteId in siteIds)
        {
            Night? night = nights.GetValueOrDefault(siteId);
            if(FindObstacle(night, published, now) is string code)
            {
                skipped.Add(new SkippedSiteResponse(siteId, code));
                continue;
            }
            open.Add(night!);
        }
        return (open, skipped);
    }

    /// <summary>Builds the drafts together and saves all of them or none.</summary>
    /// <param name="date">Date of the night.</param>
    /// <param name="strategy">Name of the planning strategy.</param>
    /// <param name="optimizeOrder">Whether to reduce the overhead by changing the order of observations.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The saved drafts and the skipped sites.</returns>
    public async Task<NightDraftsOutcome> HandleAsync(DateOnly date, string strategy, bool optimizeOrder, CancellationToken cancellationToken)
    {
        DateTimeOffset now = thisTimeProvider.GetUtcNow();
        List<Night> nights;
        List<SkippedSiteResponse> skipped;
        List<SiteSnapshot> snapshots = [];

        //Several queries have to see the same state, and it is read once for all the sites.
        await using(IDbContextTransaction reading = await thisDb.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken))
        {
            (nights, skipped) = await FindNightsAsync(date, now, cancellationToken);
            if(nights.Count > 0)
            {
                snapshots = await thisLoader.LoadSitesAsync(nights, now, cancellationToken);
            }
            await reading.CommitAsync(cancellationToken);
        }
        if(nights.Count == 0)
        {
            return new NightDraftsOutcome(TimeSpan.Zero, [], skipped);
        }

        long started = thisTimeProvider.GetTimestamp();
        IReadOnlyList<SiteDraft> drafts = await ConsortiumPlanner.BuildAsync(
            snapshots: snapshots,
            strategyName: strategy,
            optimizeOrder: optimizeOrder,
            degreeOfParallelism: Environment.ProcessorCount,
            cancellationToken: cancellationToken
        );
        TimeSpan elapsed = thisTimeProvider.GetElapsedTime(started);

        //All the drafts or none: they share the quotas, so they only make sense together.
        Dictionary<int, int> nightIds = nights.ToDictionary(n => n.SiteId, n => n.Id);
        List<BuiltSiteDraft> built = [];
        await using IDbContextTransaction writing = await thisDb.Database.BeginTransactionAsync(cancellationToken);
        foreach(SiteDraft site in drafts)
        {
            Guid planId = await thisWriter.WriteAsync(nightIds[site.SiteId], strategy, site.Draft, now, cancellationToken);
            built.Add(new BuiltSiteDraft(planId, site.Draft.PlanValue, site.Draft.Optimization));
        }
        await writing.CommitAsync(cancellationToken);
        thisMetrics.RecordPlanned(elapsed, strategy, optimizeOrder, drafts.Count);
        int assigned = drafts.Sum(d => d.Draft.Assignments.Count);
        decimal planValue = drafts.Sum(d => d.Draft.PlanValue);
        LogBuilt(
            logger: thisLogger,
            nightDate: date,
            strategy: strategy,
            orderOptimized: optimizeOrder,
            drafts: built.Count,
            assigned: assigned,
            planValue: planValue,
            elapsedMs: elapsed.TotalMilliseconds,
            skipped: skipped.Count
        );
        return new NightDraftsOutcome(elapsed, built, skipped);
    }
    #endregion
}