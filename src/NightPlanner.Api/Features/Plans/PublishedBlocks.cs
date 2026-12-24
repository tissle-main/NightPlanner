using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Plans;

namespace NightPlanner.Api.Features.Plans;

internal sealed class PublishedBlocks(AppDbContext thisDb)
{
    #region Static
    private static void Unassign(NightPlan plan, IReadOnlyCollection<int> blockIds)
    {
        List<int> assigned = plan.Assignments.Select(a => a.ObservationBlockId).Where(blockIds.Contains).ToList();
        foreach(int blockId in assigned)
        {
            plan.Unassign(blockId);
        }
    }
    #endregion

    #region Instance
    private IQueryable<NightPlan> PublishedWith(IReadOnlyCollection<int> blockIds)
    {
        return thisDb.NightPlans.Where(p => p.Status == NightPlanStatus.Published && p.Assignments.Any(a => blockIds.Contains(a.ObservationBlockId)));
    }
    public async Task<TResult> ChangeLockedAsync<TResult>(
        int programId,
        Func<Task<int[]>> findBlocksAsync,
        Func<int[], Task<TResult>> changeAsync,
        CancellationToken cancellationToken
    )
    {
        //Nights have to be locked before programs, as everywhere, but only under the lock of the program it is known which nights.
        //So the nights found in one attempt are locked first in the next one. The set only grows, so the attempts end.
        int[] lockedNightIds = [];
        while(true)
        {
            await using IDbContextTransaction transaction = await thisDb.Database.BeginTransactionAsync(cancellationToken);
            await thisDb.LockNightsAsync(lockedNightIds, cancellationToken);
            await thisDb.LockProgramAsync(programId, cancellationToken);
            int[] blockIds = await findBlocksAsync();
            int[] nightIds = await PublishedWith(blockIds).Select(p => p.NightId).ToArrayAsync(cancellationToken);
            int[] missing = nightIds.Except(lockedNightIds).ToArray();
            if(missing.Length > 0)
            {
                lockedNightIds = lockedNightIds.Concat(missing).ToArray();
                continue;
            }
            TResult result = await changeAsync(blockIds);
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
    }
    public async Task RemoveAsync(
        IReadOnlyCollection<int> blockIds,
        PlanVersionCause cause,
        string? authorId,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        List<NightPlan> plans = await PublishedWith(blockIds).ToListAsync(cancellationToken);
        foreach(NightPlan plan in plans)
        {
            IReadOnlyList<PlanVersionAssignment> previous = plan.CopyAssignments();
            Unassign(plan, blockIds);
            if(plan.RecordChange(previous, cause, authorId, now) is PlanVersion version)
            {
                thisDb.PlanVersions.Add(version);
            }
        }
    }
    #endregion
}