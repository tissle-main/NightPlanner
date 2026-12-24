using Microsoft.EntityFrameworkCore;

namespace NightPlanner.Api.Persistence;

internal static class UnscheduledBlockRemoval
{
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