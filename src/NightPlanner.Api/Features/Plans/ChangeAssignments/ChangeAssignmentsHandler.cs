using Microsoft.EntityFrameworkCore.Storage;
using NightPlanner.Api.Features.ObservationBlocks;
using NightPlanner.Api.Infrastructure;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Planning;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Api.Features.Plans.ChangeAssignments;

internal sealed partial class ChangeAssignmentsHandler(
    AppDbContext thisDb,
    PlanOpener thisOpener,
    PlanningSnapshotLoader thisLoader,
    PlanReader thisReader,
    TimeProvider thisTimeProvider,
    ILogger<ChangeAssignmentsHandler> thisLogger
)
{
    #region Static
    [LoggerMessage(Level = LogLevel.Information, Message = "Changed plan {PlanId}: {Added} added, {Moved} moved, {Removed} removed")]
    private static partial void LogChanged(ILogger logger, Guid planId, int added, int moved, int removed);

    [LoggerMessage(Level = LogLevel.Information, Message = "Plan {PlanId} was not changed: {Violations} rule violations")]
    private static partial void LogRejected(ILogger logger, Guid planId, int violations);

    private static List<RequestError> MissingBlocks(IReadOnlyList<AddedAssignment> added, OpenedPlan opened)
    {
        List<RequestError> missing = [];
        for(int i = 0; i < added.Count; i++)
        {
            if(!opened.Blocks.ContainsKey(added[i].ObId!.Value))
            {
                missing.Add(new RequestError(
                    Path: FormattableString.Invariant($"add[{i}].obId"),
                    Code: ObservationBlockCodes.NotFound,
                    Message: FormattableString.Invariant($"Observation block {added[i].ObId} was not found.")
                ));
            }
        }
        return missing;
    }
    private static void Remove(int blockId, OpenedPlan opened)
    {
        opened.Plan.Unassign(blockId);
        ObservationBlock block = opened.Blocks[blockId];
        block.ReturnToPending(opened.ProgramOf(block), ReturnReason.Removed);
    }
    private static void Move(MovedAssignment moved, OpenedPlan opened)
    {
        Assignment current = opened.Plan.AssignmentOf(moved.ObId!.Value);
        ObservationBlock block = opened.Blocks[current.ObservationBlockId];
        block.RequireMovable();
        DateTimeOffset start = moved.Start ?? current.Start;
        opened.Plan.Move(
            observationBlockId: block.Id,
            telescopeId: moved.TelescopeId ?? current.TelescopeId,
            instrumentId: moved.InstrumentId ?? current.InstrumentId,
            start: start,
            end: start.AddMinutes(block.DurationMinutes)
        );
    }
    private static void Add(AddedAssignment added, OpenedPlan opened)
    {
        ObservationBlock block = opened.Blocks[added.ObId!.Value];
        DateTimeOffset start = added.Start!.Value;
        opened.Plan.Assign(
            observationBlockId: block.Id,
            telescopeId: added.TelescopeId!.Value,
            instrumentId: added.InstrumentId!.Value,
            start: start,
            end: start.AddMinutes(block.DurationMinutes)
        );
    }
    #endregion

    #region Instance
    public async Task<PlanChangeOutcome> HandleAsync(
        Guid planId,
        ChangeAssignmentsRequest request,
        string userId,
        CancellationToken cancellationToken
    )
    {
        IReadOnlyList<AddedAssignment> added = request.Add ?? [];
        IReadOnlyList<MovedAssignment> moved = request.Move ?? [];
        IReadOnlyList<int> removed = request.Remove ?? [];
        int[] addedIds = added.Select(a => a.ObId!.Value).ToArray();

        await using IDbContextTransaction transaction = await thisDb.Database.BeginTransactionAsync(cancellationToken);
        OpenedPlan? opened = await thisOpener.OpenAsync(planId, addedIds, cancellationToken);
        if(opened is null)
        {
            return PlanChangeOutcome.NotFound;
        }
        DateTimeOffset now = thisTimeProvider.GetUtcNow();
        opened.Plan.RequirePublished();
        opened.Night.RequireNotEnded(now);
        List<RequestError> missing = MissingBlocks(added, opened);
        if(missing.Count > 0)
        {
            return PlanChangeOutcome.Invalid(missing);
        }

        //The snapshot is read before anything is saved, so it describes the state without the change.
        PlanningSnapshot snapshot = await thisLoader.LoadBlocksAsync(opened.Site, opened.Night, opened.Blocks.Keys.ToArray(), now, cancellationToken);
        IReadOnlyList<DraftAssignment> before = opened.Plan.ToChecked();
        IReadOnlyList<PlanVersionAssignment> previous = opened.Plan.CopyAssignments();
        foreach(int blockId in removed)
        {
            Remove(blockId, opened);
        }
        foreach(MovedAssignment move in moved)
        {
            Move(move, opened);
        }
        foreach(AddedAssignment addition in added)
        {
            Add(addition, opened);
        }
        IReadOnlyList<RuleViolation> violations = NightPlanChecker.CheckChange(snapshot, before, opened.Plan.ToChecked());
        if(violations.Count > 0)
        {
            LogRejected(thisLogger, planId, violations.Count);
            return PlanChangeOutcome.Violated(violations);
        }

        //Only now: the quota rule has to report every violation instead of the first exception of the domain model.
        foreach(int blockId in addedIds)
        {
            ObservationBlock block = opened.Blocks[blockId];
            block.Schedule(opened.ProgramOf(block));
        }
        if(opened.Plan.RecordChange(previous, PlanVersionCause.ManualChange, userId, now.ToWholeMinute()) is PlanVersion version)
        {
            thisDb.PlanVersions.Add(version);
        }
        await thisDb.SaveChangesAsync(cancellationToken);
        await thisDb.RemoveUnscheduledAsync(planId, addedIds, cancellationToken);
        PlanResponse? response = await thisReader.ReadAsync(planId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        LogChanged(thisLogger, planId, added.Count, moved.Count, removed.Count);
        return PlanChangeOutcome.Changed(response!);
    }
    #endregion
}