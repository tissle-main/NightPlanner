using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Infrastructure;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Programs;
using NightPlanner.Planning;
using NightPlanner.Planning.Replanning;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Api.Features.Plans.Replan;

/// <summary>Adapts published plans after the weather or the availability of telescopes has changed.</summary>
/// <param name="thisDb">Database of the application.</param>
/// <param name="thisLoader">Loader of the planning data.</param>
/// <param name="thisTimeProvider">Source of the current time.</param>
internal sealed class PlanReplanner(AppDbContext thisDb, PlanningSnapshotLoader thisLoader, TimeProvider thisTimeProvider)
{
    #region Static
    /// <summary>Applies the removals to the plan and returns the blocks to the queue.</summary>
    /// <param name="removal">Assignments to remove.</param>
    /// <param name="opened">Plan to change, with everything the change needs.</param>
    /// <param name="reason">Why the blocks leave the plan.</param>
    private static void Remove(NightRemoval removal, OpenedPlan opened, ReturnReason reason)
    {
        foreach(RemovedAssignment removed in removal.Removed)
        {
            ObservationBlock block = opened.Blocks[removed.Assignment.BlockId];
            block.ReturnToPending(opened.ProgramOf(block), reason);
            opened.Plan.Unassign(block.Id);
        }
    }
    #endregion

    #region Instance
    /// <summary>Removes the assignments that became impossible.</summary>
    /// <param name="opened">Plan to change, with everything the change needs.</param>
    /// <param name="trigger">Event that makes the plans change.</param>
    /// <param name="now">Current time, UTC.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The removed assignments.</returns>
    private async Task<NightRemoval> RemoveAsync(
        OpenedPlan opened,
        ReplanTrigger trigger,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        PlanningSnapshot snapshot = await thisLoader.LoadBlocksAsync(
            site: opened.Site,
            night: opened.Night,
            blockIds: opened.Blocks.Keys.ToArray(),
            now: now,
            cancellationToken: cancellationToken
        );
        NightRemoval removal = NightReplanner.RemoveViolating(
            night: new PublishedNight(snapshot, opened.Plan.ToChecked()),
            rule: trigger.Rule,
            cancellationToken: cancellationToken
        );
        Remove(removal, opened, trigger.Reason);
        await thisDb.SaveChangesAsync(cancellationToken);
        return removal;
    }

    /// <summary>Applies the additions to the plan and schedules the blocks.</summary>
    /// <param name="refill">Assignments to add.</param>
    /// <param name="opened">Plan to change, with everything the change needs.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Task that completes when the work is done.</returns>
    private async Task AddAsync(NightRefill refill, OpenedPlan opened, CancellationToken cancellationToken)
    {
        int[] ids = refill.Added.Select(a => a.BlockId).ToArray();
        IQueryable<ObservationBlock> added = thisDb.ObservationBlocks.Where(o => ids.Contains(o.Id));
        Dictionary<int, ObservationBlock> blocks = await added.ToDictionaryAsync(o => o.Id, cancellationToken);
        int[] programIds = blocks.Values.Select(b => b.ProgramId).OfType<int>().Distinct().ToArray();
        IQueryable<ScienceProgram> owners = thisDb.Programs.Where(p => programIds.Contains(p.Id));
        Dictionary<int, ScienceProgram> programs = await owners.ToDictionaryAsync(p => p.Id, cancellationToken);
        foreach(DraftAssignment assignment in refill.Added)
        {
            ObservationBlock block = blocks[assignment.BlockId];
            block.Schedule(block.ProgramId is int programId ? programs[programId] : null);
            opened.Plan.Assign(block.Id, assignment.TelescopeId, assignment.InstrumentId, assignment.Start, assignment.End);
        }
        await thisDb.SaveChangesAsync(cancellationToken);
        await thisDb.RemoveUnscheduledAsync(opened.Plan.Id, ids, cancellationToken);
    }

    /// <summary>Fills the free time of the plan.</summary>
    /// <param name="opened">Plan to change, with everything the change needs.</param>
    /// <param name="removedIds">Identifiers of the blocks that were just removed from the plan.</param>
    /// <param name="now">Current time, UTC.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The added assignments.</returns>
    private async Task<NightRefill> FillAsync(
        OpenedPlan opened,
        IReadOnlyCollection<int> removedIds,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        IReadOnlyList<DraftAssignment> kept = opened.Plan.ToChecked();
        PlanningSnapshot snapshot = await thisLoader.LoadReplanningAsync(
            site: opened.Site,
            night: opened.Night,
            plannedIds: kept.Select(a => a.BlockId).ToArray(),
            removedIds: removedIds,
            now: now,
            cancellationToken: cancellationToken
        );
        NightRefill refill = NightReplanner.Fill(new PublishedNight(snapshot, kept), cancellationToken);
        await AddAsync(refill, opened, cancellationToken);
        return refill;
    }

    /// <summary>Changes the opened plans within the current transaction and returns what was changed.</summary>
    /// <param name="plans">Opened plans.</param>
    /// <param name="trigger">Event that makes the plans change.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The changes of each plan.</returns>
    public async Task<IReadOnlyList<ReplannedNight>> ReplanAsync(
        IReadOnlyList<OpenedPlan> plans,
        ReplanTrigger trigger,
        CancellationToken cancellationToken
    )
    {
        //Read after the locks: the wait can be long enough for another block to start.
        DateTimeOffset now = thisTimeProvider.GetUtcNow();

        //All nights are cleared before the first one is filled, so that a block removed from a later night can take an earlier one.
        List<IReadOnlyList<PlanVersionAssignment>> previous = plans.Select(p => p.Plan.CopyAssignments()).ToList();
        List<NightRemoval> removals = [];
        foreach(OpenedPlan opened in plans)
        {
            removals.Add(await RemoveAsync(opened, trigger, now, cancellationToken));
        }
        int[] removedIds = removals.SelectMany(r => r.Removed).Select(r => r.Assignment.BlockId).ToArray();
        List<ReplannedNight> replanned = [];
        foreach((OpenedPlan opened, NightRemoval removal, IReadOnlyList<PlanVersionAssignment> before) in plans.Zip(removals, previous))
        {
            int unchanged = opened.Plan.Assignments.Count;
            NightRefill refill = await FillAsync(opened, removedIds, now, cancellationToken);
            if(opened.Plan.RecordChange(before, trigger.Cause, trigger.AuthorId, now.ToWholeMinute()) is PlanVersion version)
            {
                thisDb.PlanVersions.Add(version);
            }
            replanned.Add(new ReplannedNight(opened, removal, refill, unchanged));
        }
        return replanned;
    }
    #endregion
}