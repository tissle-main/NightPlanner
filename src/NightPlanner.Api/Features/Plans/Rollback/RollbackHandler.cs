using Microsoft.EntityFrameworkCore.Storage;
using NightPlanner.Api.Infrastructure;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Planning;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Api.Features.Plans.Rollback;

internal sealed partial class RollbackHandler(
    AppDbContext thisDb,
    PlanOpener thisOpener,
    PlanningSnapshotLoader thisLoader,
    PlanReader thisReader,
    TimeProvider thisTimeProvider,
    ILogger<RollbackHandler> thisLogger
)
{
    #region Static
    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Rolled plan {PlanId} back to version {Number}: {Added} added, {Moved} moved, {Removed} removed"
    )]
    private static partial void LogRolledBack(ILogger logger, Guid planId, int number, int added, int moved, int removed);

    [LoggerMessage(Level = LogLevel.Information, Message = "Plan {PlanId} was not rolled back to version {Number}: {Violations} rule violations")]
    private static partial void LogRejected(ILogger logger, Guid planId, int number, int violations);

    private static PlanDiff FindChanges(PlanVersion version, OpenedPlan opened, DateTimeOffset now)
    {
        IReadOnlyList<PlanVersionAssignment> current = opened.Plan.CopyAssignments();

        //A block whose time has come is being observed, even if its status does not say so yet.
        IEnumerable<PlanVersionAssignment> begun = current.Where(a => a.Start < now || opened.Blocks[a.ObservationBlockId].IsExecuted);
        return version.RestoreOver(current, begun.Select(a => a.ObservationBlockId).ToHashSet());
    }
    private static void Apply(PlanDiff changes, OpenedPlan opened)
    {
        foreach(PlanVersionAssignment removed in changes.Removed)
        {
            opened.Plan.Unassign(removed.ObservationBlockId);
            ObservationBlock block = opened.Blocks[removed.ObservationBlockId];
            block.ReturnToPending(opened.ProgramOf(block), ReturnReason.RolledBack);
        }
        foreach(PlanVersionAssignment moved in changes.Moved.Select(m => m.To))
        {
            opened.Plan.Move(moved.ObservationBlockId, moved.TelescopeId, moved.InstrumentId, moved.Start, moved.End);
        }
        foreach(PlanVersionAssignment added in changes.Added)
        {
            opened.Plan.Assign(added.ObservationBlockId, added.TelescopeId, added.InstrumentId, added.Start, added.End);
        }
    }
    #endregion

    #region Instance
    public async Task<PlanChangeOutcome> HandleAsync(PlanVersion version, string userId, CancellationToken cancellationToken)
    {
        await using IDbContextTransaction transaction = await thisDb.Database.BeginTransactionAsync(cancellationToken);
        int[] restoredIds = version.Assignments.Select(a => a.ObservationBlockId).ToArray();
        OpenedPlan? opened = await thisOpener.OpenAsync(version.PlanId, restoredIds, cancellationToken);
        if(opened is null)
        {
            return PlanChangeOutcome.NotFound;
        }
        DateTimeOffset now = thisTimeProvider.GetUtcNow();
        opened.Plan.RequirePublished();
        opened.Night.RequireNotEnded(now);

        //The snapshot is read before anything is saved, so it describes the state without the change.
        PlanningSnapshot snapshot = await thisLoader.LoadBlocksAsync(opened.Site, opened.Night, opened.Blocks.Keys.ToArray(), now, cancellationToken);
        IReadOnlyList<DraftAssignment> before = opened.Plan.ToChecked();
        PlanDiff changes = FindChanges(version, opened, now);
        Apply(changes, opened);
        IReadOnlyList<RuleViolation> violations = NightPlanChecker.CheckRollback(snapshot, before, opened.Plan.ToChecked());
        if(violations.Count > 0)
        {
            LogRejected(thisLogger, version.PlanId, version.Number, violations.Count);
            return PlanChangeOutcome.Violated(violations);
        }

        //Only now: the quota rule has to report every violation instead of the first exception of the domain model.
        int[] addedIds = changes.Added.Select(a => a.ObservationBlockId).ToArray();
        foreach(int blockId in addedIds)
        {
            ObservationBlock block = opened.Blocks[blockId];
            block.Schedule(opened.ProgramOf(block));
        }
        thisDb.PlanVersions.Add(opened.Plan.RecordRollback(version.Number, userId, now.ToWholeMinute()));
        await thisDb.SaveChangesAsync(cancellationToken);
        await thisDb.RemoveUnscheduledAsync(version.PlanId, addedIds, cancellationToken);
        PlanResponse? response = await thisReader.ReadAsync(version.PlanId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        LogRolledBack(
            logger: thisLogger,
            planId: version.PlanId,
            number: version.Number,
            added: changes.Added.Count,
            moved: changes.Moved.Count,
            removed: changes.Removed.Count
        );
        return PlanChangeOutcome.Changed(response!);
    }
    #endregion
}