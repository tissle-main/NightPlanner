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

/// <summary>Applies manual changes to a published plan, all or none.</summary>
/// <param name="thisDb">Database of the application.</param>
/// <param name="thisOpener">Opens the plans for a change.</param>
/// <param name="thisLoader">Loader of the planning data.</param>
/// <param name="thisReader">Reader of the data.</param>
/// <param name="thisTimeProvider">Source of the current time.</param>
/// <param name="thisLogger">Logger to write to.</param>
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
    /// <summary>Logs an applied change.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="planId">Identifier of the plan.</param>
    /// <param name="added">Number of added items.</param>
    /// <param name="moved">Number of moved blocks.</param>
    /// <param name="removed">Number of removed assignments.</param>
    [LoggerMessage(Level = LogLevel.Information, Message = "Changed plan {PlanId}: {Added} added, {Moved} moved, {Removed} removed")]
    private static partial void LogChanged(ILogger logger, Guid planId, int added, int moved, int removed);

    /// <summary>Logs a change rejected by the rules.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="planId">Identifier of the plan.</param>
    /// <param name="violations">Number of broken rules.</param>
    [LoggerMessage(Level = LogLevel.Information, Message = "Plan {PlanId} was not changed: {Violations} rule violations")]
    private static partial void LogRejected(ILogger logger, Guid planId, int violations);

    /// <summary>Returns an error for every added block that does not exist.</summary>
    /// <param name="added">Assignments to add.</param>
    /// <param name="opened">Plan with the blocks that were found.</param>
    /// <returns>An error for every added block that does not exist.</returns>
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

    /// <summary>Removes a block from the plan and returns it to the queue.</summary>
    /// <param name="blockId">Identifier of the observation block.</param>
    /// <param name="opened">Plan to change, with everything the change needs.</param>
    private static void Remove(int blockId, OpenedPlan opened)
    {
        opened.Plan.Unassign(blockId);
        ObservationBlock block = opened.Blocks[blockId];
        block.ReturnToPending(opened.ProgramOf(block), ReturnReason.Removed);
    }

    /// <summary>Moves a block; values that are not given stay as they are.</summary>
    /// <param name="moved">New place of the block.</param>
    /// <param name="opened">Plan to change, with everything the change needs.</param>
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

    /// <summary>Adds a block to the plan.</summary>
    /// <param name="added">Assignment to add.</param>
    /// <param name="opened">Plan to change, with everything the change needs.</param>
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
    /// <summary>Applies the changes if the resulting plan follows the rules.</summary>
    /// <param name="planId">Identifier of the plan.</param>
    /// <param name="request">Body of the request.</param>
    /// <param name="userId">Identifier of the user who makes the change.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The changed plan, or the reasons why the change is not possible.</returns>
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