using Microsoft.EntityFrameworkCore;

namespace NightPlanner.Api.Persistence;

/// <summary>Keeps the list of unplanned blocks up to date.</summary>
internal static class UnscheduledBlockRemoval
{
    /// <summary>Removes the blocks from the list of the plan.</summary>
    /// <param name="db">Database of the application.</param>
    /// <param name="planId">Identifier of the plan.</param>
    /// <param name="blockIds">Identifiers of the observation blocks.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Task that completes when the work is done.</returns>
    public static async Task RemoveUnscheduledAsync(
        this AppDbContext db,
        Guid planId,
        IReadOnlyCollection<int> blockIds,
        CancellationToken cancellationToken
    )
    {
        //A block that has got a place in the plan is no longer one that could not be placed.
        IQueryable<UnscheduledPlanBlock> listed = db.UnscheduledPlanBlocks.Where(
            u => u.PlanId == planId && blockIds.Contains(u.ObservationBlockId)
        );
        await listed.ExecuteDeleteAsync(cancellationToken);
    }
}