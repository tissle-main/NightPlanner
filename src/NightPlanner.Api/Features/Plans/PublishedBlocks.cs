using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Plans;

namespace NightPlanner.Api.Features.Plans;

/// <summary>Changes blocks that can be in published plans.</summary>
/// <param name="thisDb">Database of the application.</param>
internal sealed class PublishedBlocks(AppDbContext thisDb)
{
    #region Static
    /// <summary>Removes those of the blocks that are in the plan.</summary>
    /// <param name="plan">Plan of the night.</param>
    /// <param name="blockIds">Identifiers of the observation blocks.</param>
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
    /// <summary>Returns the published plans that have any of the blocks.</summary>
    /// <param name="blockIds">Identifiers of the observation blocks.</param>
    /// <returns>The published plans that have any of the blocks.</returns>
    private IQueryable<NightPlan> PublishedWith(IReadOnlyCollection<int> blockIds)
    {
        return thisDb.NightPlans.Where(p => p.Status == NightPlanStatus.Published && p.Assignments.Any(a => blockIds.Contains(a.ObservationBlockId)));
    }

    /// <summary>Runs a change after locking the program and all the nights where its blocks are planned.</summary>
    /// <typeparam name="TResult">Type of the result of the change.</typeparam>
    /// <param name="programId">Identifier of the program.</param>
    /// <param name="findBlocksAsync">Finds the blocks to change; is called under the lock of the program.</param>
    /// <param name="changeAsync">Change to run under the locks; receives the identifiers of the blocks.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Result of the change.</returns>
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

    /// <summary>Removes the blocks from the published plans and saves new versions of the plans.</summary>
    /// <param name="blockIds">Identifiers of the observation blocks.</param>
    /// <param name="cause">What led to the change.</param>
    /// <param name="authorId">User who made the change; null when the system did.</param>
    /// <param name="now">Current time, UTC.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Task that completes when the work is done.</returns>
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