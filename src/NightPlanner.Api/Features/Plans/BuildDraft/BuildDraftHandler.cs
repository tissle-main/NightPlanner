using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NightPlanner.Api.Infrastructure.Observability;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Sites;
using NightPlanner.Planning;
using NightPlanner.Planning.Snapshots;
using Npgsql;
using NpgsqlTypes;

namespace NightPlanner.Api.Features.Plans.BuildDraft;

internal sealed partial class BuildDraftHandler(
    AppDbContext thisDb,
    PlanningSnapshotLoader thisLoader,
    PlanningMetrics thisMetrics,
    TimeProvider thisTimeProvider,
    ILogger<BuildDraftHandler> thisLogger
)
{
    #region Static
    private const string CopyUnscheduledSql = "COPY unscheduled_plan_blocks (plan_id, observation_block_id, reason) FROM STDIN (FORMAT BINARY)";

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Built draft {PlanId} for night {NightId} with {Strategy}: "
            + "{Assigned} assigned, {Unscheduled} unscheduled, value {PlanValue}, {ElapsedMs} ms"
    )]
    private static partial void LogBuilt(
        ILogger logger,
        Guid planId,
        int nightId,
        string strategy,
        int assigned,
        int unscheduled,
        decimal planValue,
        double elapsedMs
    );
    private static DateTimeOffset WholeMinute(DateTimeOffset time)
    {
        return time.AddTicks(-(time.Ticks % TimeSpan.TicksPerMinute));
    }
    #endregion

    #region Instance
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
    private async Task CopyUnscheduledAsync(Guid planId, IReadOnlyList<UnscheduledBlock> unscheduled, CancellationToken cancellationToken)
    {
        NpgsqlConnection connection = (NpgsqlConnection)thisDb.Database.GetDbConnection();
        await using NpgsqlBinaryImporter importer = await connection.BeginBinaryImportAsync(CopyUnscheduledSql, cancellationToken);
        foreach(UnscheduledBlock block in unscheduled)
        {
            await importer.StartRowAsync(cancellationToken);
            await importer.WriteAsync(planId, NpgsqlDbType.Uuid, cancellationToken);
            await importer.WriteAsync(block.BlockId, NpgsqlDbType.Integer, cancellationToken);
            await importer.WriteAsync(block.Reason, NpgsqlDbType.Varchar, cancellationToken);
        }
        await importer.CompleteAsync(cancellationToken);
    }
    private async Task<Guid> SaveAsync(
        int nightId,
        string strategy,
        NightPlanDraft draft,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        NightPlan plan = new(nightId, WholeMinute(now), strategy);
        foreach(DraftAssignment assignment in draft.Assignments)
        {
            plan.Assign(assignment.BlockId, assignment.TelescopeId, assignment.InstrumentId, assignment.Start, assignment.End);
        }
        await using IDbContextTransaction transaction = await thisDb.Database.BeginTransactionAsync(cancellationToken);
        thisDb.NightPlans.Add(plan);
        await thisDb.SaveChangesAsync(cancellationToken);
        await CopyUnscheduledAsync(plan.Id, draft.Unscheduled, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return plan.Id;
    }
    public async Task<BuiltDraft> HandleAsync(Site site, Night night, string strategy, CancellationToken cancellationToken)
    {
        DateTimeOffset now = thisTimeProvider.GetUtcNow();
        night.RequireNotEnded(now);
        PlanningSnapshot snapshot = await LoadAsync(site, night, now, cancellationToken);

        long started = thisTimeProvider.GetTimestamp();
        NightPlanDraft draft = NightPlanBuilder.Build(snapshot, strategy, cancellationToken);
        TimeSpan elapsed = thisTimeProvider.GetElapsedTime(started);

        Guid planId = await SaveAsync(night.Id, strategy, draft, now, cancellationToken);
        thisMetrics.RecordPlanned(elapsed, strategy);
        LogBuilt(
            logger: thisLogger,
            planId: planId,
            nightId: night.Id,
            strategy: strategy,
            assigned: draft.Assignments.Count,
            unscheduled: draft.Unscheduled.Count,
            planValue: draft.PlanValue,
            elapsedMs: elapsed.TotalMilliseconds
        );
        return new BuiltDraft(planId, elapsed);
    }
    #endregion
}