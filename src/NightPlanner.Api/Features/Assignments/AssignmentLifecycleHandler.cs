using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NightPlanner.Api.Features.Plans;
using NightPlanner.Api.Infrastructure;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;

namespace NightPlanner.Api.Features.Assignments;

internal sealed partial class AssignmentLifecycleHandler(
    AppDbContext thisDb,
    PlanOpener thisOpener,
    TimeProvider thisTimeProvider,
    ILogger<AssignmentLifecycleHandler> thisLogger
)
{
    #region Static
    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Observation block {ObservationBlockId} of assignment {AssignmentId} in plan {PlanId} is now {Status}"
    )]
    private static partial void LogChanged(
        ILogger logger,
        int observationBlockId,
        int assignmentId,
        Guid planId,
        ObservationBlockStatus status
    );
    #endregion

    #region Instance
    private async Task<AssignmentResponse?> ChangeAsync(
        int assignmentId,
        Func<OpenedPlan, ObservationBlock, DateTimeOffset, Task> changeAsync,
        CancellationToken cancellationToken
    )
    {
        IQueryable<NightPlan> owners = thisDb.NightPlans.Where(p => p.Assignments.Any(a => a.Id == assignmentId));
        IQueryable<Guid?> ownerIds = owners.Select(p => (Guid?)p.Id);
        if(await ownerIds.SingleOrDefaultAsync(cancellationToken) is not Guid planId)
        {
            return null;
        }
        await using IDbContextTransaction transaction = await thisDb.Database.BeginTransactionAsync(cancellationToken);
        OpenedPlan? opened = await thisOpener.OpenAsync(planId, [], cancellationToken);
        if(opened is null)
        {
            return null;
        }

        //Looked up again under the lock: another change of the plan could have removed the assignment in the meantime.
        Assignment? assignment = opened.Plan.Assignments.SingleOrDefault(a => a.Id == assignmentId);
        if(assignment is null)
        {
            return null;
        }
        opened.Plan.RequirePublished();
        ObservationBlock block = opened.Blocks[assignment.ObservationBlockId];
        await changeAsync(opened, block, thisTimeProvider.GetUtcNow());
        await thisDb.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        LogChanged(thisLogger, block.Id, assignmentId, planId, block.Status);
        return new AssignmentResponse(
            AssignmentId: assignmentId,
            PlanId: planId,
            ObId: block.Id,
            Status: block.Status.ToString(),
            FailedAttempts: block.FailedAttempts,
            StartedAt: block.StartedAt,
            CompletedAt: block.CompletedAt
        );
    }
    public Task<AssignmentResponse?> StartAsync(int assignmentId, CancellationToken cancellationToken)
    {
        return ChangeAsync(assignmentId, StartBlockAsync, cancellationToken);

        async Task StartBlockAsync(OpenedPlan opened, ObservationBlock block, DateTimeOffset now)
        {
            opened.Night.RequireStarted(now);
            opened.Night.RequireNotEnded(now);
            block.Start(now.ToWholeMinute());
            IEnumerable<ObservationBlock> running = opened.Blocks.Values.Where(b => b.Status == ObservationBlockStatus.InProgress);
            opened.Plan.RequireTelescopeFree(block.Id, running.Select(b => b.Id).ToHashSet());

            //A predecessor can belong to another plan. A completed block never changes again, so it does not have to be locked.
            int[] predecessorIds = block.Dependencies.Select(d => d.PredecessorId).ToArray();
            IQueryable<ObservationBlock> named = thisDb.ObservationBlocks.Where(o => predecessorIds.Contains(o.Id));
            block.RequirePredecessorsCompleted(await named.ToListAsync(cancellationToken), now.ToWholeMinute());
        }
    }
    public Task<AssignmentResponse?> CompleteAsync(int assignmentId, CancellationToken cancellationToken)
    {
        return ChangeAsync(assignmentId, CompleteBlockAsync, cancellationToken);

        static Task CompleteBlockAsync(OpenedPlan opened, ObservationBlock block, DateTimeOffset now)
        {
            block.Complete(opened.ProgramOf(block), now.ToWholeMinute());
            return Task.CompletedTask;
        }
    }
    public Task<AssignmentResponse?> FailAsync(int assignmentId, string userId, CancellationToken cancellationToken)
    {
        return ChangeAsync(assignmentId, FailBlockAsync, cancellationToken);

        Task FailBlockAsync(OpenedPlan opened, ObservationBlock block, DateTimeOffset now)
        {
            IReadOnlyList<PlanVersionAssignment> previous = opened.Plan.CopyAssignments();
            block.Fail(opened.ProgramOf(block));

            //The block can be planned again. If it kept its place here, it could be in two published plans at once.
            opened.Plan.Unassign(block.Id);
            if(opened.Plan.RecordChange(previous, PlanVersionCause.Failure, userId, now.ToWholeMinute()) is PlanVersion version)
            {
                thisDb.PlanVersions.Add(version);
            }
            return Task.CompletedTask;
        }
    }
    #endregion
}