using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NightPlanner.Api.Infrastructure.Observability;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.Sites;
using NightPlanner.Planning;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Api.Features.Plans.BuildDraft;

/// <summary>Builds and saves the draft of a plan.</summary>
/// <param name="thisDb">Database of the application.</param>
/// <param name="thisLoader">Loader of the planning data.</param>
/// <param name="thisWriter">Saves the drafts.</param>
/// <param name="thisMetrics">Metrics of the planning.</param>
/// <param name="thisTimeProvider">Source of the current time.</param>
/// <param name="thisLogger">Logger to write to.</param>
/// <remarks>The plan is calculated outside of transactions, so a long calculation holds no locks.</remarks>
internal sealed partial class BuildDraftHandler(
    AppDbContext thisDb,
    PlanningSnapshotLoader thisLoader,
    DraftWriter thisWriter,
    PlanningMetrics thisMetrics,
    TimeProvider thisTimeProvider,
    ILogger<BuildDraftHandler> thisLogger
)
{
    #region Static
    /// <summary>Logs the size, value and timing of a draft.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="planId">Identifier of the plan.</param>
    /// <param name="nightId">Identifier of the night.</param>
    /// <param name="strategy">Name of the planning strategy.</param>
    /// <param name="orderOptimized">Whether the order of observations was optimized.</param>
    /// <param name="assigned">Number of planned blocks.</param>
    /// <param name="unscheduled">Number of blocks that did not get into the plan.</param>
    /// <param name="planValue">Value of the plan.</param>
    /// <param name="elapsedMs">Time taken, in milliseconds.</param>
    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Built draft {PlanId} for night {NightId} with {Strategy}, order optimized: {OrderOptimized}: "
            + "{Assigned} assigned, {Unscheduled} unscheduled, value {PlanValue}, {ElapsedMs} ms"
    )]
    private static partial void LogBuilt(
        ILogger logger,
        Guid planId,
        int nightId,
        string strategy,
        bool orderOptimized,
        int assigned,
        int unscheduled,
        decimal planValue,
        double elapsedMs
    );
    #endregion

    #region Instance
    /// <summary>Loads the planning data in one consistent state.</summary>
    /// <param name="site">Site of the night.</param>
    /// <param name="night">Night with its installed instruments.</param>
    /// <param name="now">Current time, UTC.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The planning data of the night.</returns>
    private async Task<PlanningSnapshot> LoadAsync(Site site, Night night, DateTimeOffset now, CancellationToken cancellationToken)
    {
        //Several queries have to see the same state: a predecessor completed between them would be neither pending nor completed.
        await using IDbContextTransaction transaction = await thisDb.Database.BeginTransactionAsync(
            isolationLevel: IsolationLevel.RepeatableRead,
            cancellationToken: cancellationToken
        );
        PlanningSnapshot snapshot = await thisLoader.LoadCandidatesAsync(site, night, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return snapshot;
    }

    /// <summary>Saves the draft and returns its identifier.</summary>
    /// <param name="nightId">Identifier of the night.</param>
    /// <param name="strategy">Name of the planning strategy.</param>
    /// <param name="draft">Draft to save.</param>
    /// <param name="now">Current time, UTC.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Identifier of the saved plan.</returns>
    private async Task<Guid> SaveAsync(int nightId, string strategy, NightPlanDraft draft, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using IDbContextTransaction transaction = await thisDb.Database.BeginTransactionAsync(cancellationToken);
        Guid planId = await thisWriter.WriteAsync(nightId, strategy, draft, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return planId;
    }

    /// <summary>Builds a draft with the strategy and saves it.</summary>
    /// <param name="site">Site of the night.</param>
    /// <param name="night">Night with its installed instruments.</param>
    /// <param name="strategy">Name of the planning strategy.</param>
    /// <param name="optimizeOrder">Whether to reduce the overhead by changing the order of observations.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The saved draft with the facts about its calculation.</returns>
    public async Task<BuiltDraft> HandleAsync(Site site, Night night, string strategy, bool optimizeOrder, CancellationToken cancellationToken)
    {
        DateTimeOffset now = thisTimeProvider.GetUtcNow();
        night.RequireNotEnded(now);
        PlanningSnapshot snapshot = await LoadAsync(site, night, now, cancellationToken);

        long started = thisTimeProvider.GetTimestamp();
        NightPlanDraft draft = NightPlanBuilder.Build(snapshot, strategy, optimizeOrder, cancellationToken);
        TimeSpan elapsed = thisTimeProvider.GetElapsedTime(started);

        Guid planId = await SaveAsync(night.Id, strategy, draft, now, cancellationToken);
        thisMetrics.RecordPlanned(elapsed, strategy, optimizeOrder, sites: 1);
        LogBuilt(
            logger: thisLogger,
            planId: planId,
            nightId: night.Id,
            strategy: strategy,
            orderOptimized: optimizeOrder,
            assigned: draft.Assignments.Count,
            unscheduled: draft.Unscheduled.Count,
            planValue: draft.PlanValue,
            elapsedMs: elapsed.TotalMilliseconds
        );
        return new BuiltDraft(planId, elapsed, draft.Optimization);
    }
    #endregion
}