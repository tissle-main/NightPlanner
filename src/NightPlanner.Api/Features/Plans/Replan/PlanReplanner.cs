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

internal sealed class PlanReplanner(AppDbContext thisDb, PlanningSnapshotLoader thisLoader, TimeProvider thisTimeProvider)
{
    #region Static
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