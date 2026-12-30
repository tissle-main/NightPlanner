using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NightPlanner.Api.Features.Plans;
using NightPlanner.Api.Infrastructure;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Api.Features.Assignments;

/// <summary>Changes the status of an assigned block during the night.</summary>
/// <param name="thisDb">Database of the application.</param>
/// <param name="thisOpener">Opens the plans for a change.</param>
/// <param name="thisTimeProvider">Source of the current time.</param>
/// <param name="thisLogger">Logger to write to.</param>
internal sealed partial class AssignmentLifecycleHandler(
    AppDbContext thisDb,
    PlanOpener thisOpener,
    TimeProvider thisTimeProvider,
    ILogger<AssignmentLifecycleHandler> thisLogger
)
{
    #region Static
    /// <summary>Logs the new status of a block.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="observationBlockId">Identifier of the observation block.</param>
    /// <param name="assignmentId">Identifier of the assignment.</param>
    /// <param name="planId">Identifier of the plan.</param>
    /// <param name="status">New status of the block.</param>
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
    /// <summary>Runs a change under the locks of the plan and saves it; returns null when the assignment does not exist.</summary>
    /// <param name="assignmentId">Identifier of the assignment.</param>
    /// <param name="changeAsync">Change to run; receives the opened plan, the block and the current time.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The changed assignment, or null when it does not exist.</returns>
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

    /// <summary>Throws when the observation started now would get into a maintenance window.</summary>
    /// <param name="assignment">Assignment whose observation is about to start.</param>
    /// <param name="now">Current time, UTC.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Task that completes when the work is done.</returns>
    /// <exception cref="DomainException">The observation would get into a maintenance window.</exception>
    private async Task RequireNoMaintenanceAsync(Assignment assignment, DateTimeOffset now, CancellationToken cancellationToken)
    {
        //A block that is late stays in the plan when a maintenance window is added, so the window is checked here once more.
        TimeInterval planned = new(assignment.Start, assignment.End);
        DateTimeOffset lateEnd = now.AddMinutes(planned.DurationMinutes);
        DateTimeOffset last = assignment.End > lateEnd ? assignment.End : lateEnd;
        IQueryable<MaintenanceWindow> windows = thisDb.MaintenanceWindows.AsNoTracking().Where(
            w => w.TelescopeId == assignment.TelescopeId && w.Start < last && w.End > assignment.Start
        );
        foreach(MaintenanceWindow window in await windows.ToListAsync(cancellationToken))
        {
            window.RequireStartAllowed(assignment.ObservationBlockId, planned, now);
        }
    }

    /// <summary>Starts the observation when the night, telescope and predecessors allow it.</summary>
    /// <param name="assignmentId">Identifier of the assignment.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The changed assignment, or null when it does not exist.</returns>
    public Task<AssignmentResponse?> StartAsync(int assignmentId, CancellationToken cancellationToken)
    {
        return ChangeAsync(assignmentId, StartBlockAsync, cancellationToken);

        async Task StartBlockAsync(OpenedPlan opened, ObservationBlock block, DateTimeOffset now)
        {
            opened.Night.RequireStarted(now);
            opened.Night.RequireNotEnded(now);
            block.Start(now.ToWholeMinute());
            await RequireNoMaintenanceAsync(opened.Plan.AssignmentOf(block.Id), now, cancellationToken);
            IEnumerable<ObservationBlock> running = opened.Blocks.Values.Where(b => b.Status == ObservationBlockStatus.InProgress);
            opened.Plan.RequireTelescopeFree(block.Id, running.Select(b => b.Id).ToHashSet());

            //A predecessor can belong to another plan. A completed block never changes again, so it does not have to be locked.
            int[] predecessorIds = block.Dependencies.Select(d => d.PredecessorId).ToArray();
            IQueryable<ObservationBlock> named = thisDb.ObservationBlocks.Where(o => predecessorIds.Contains(o.Id));
            block.RequirePredecessorsCompleted(await named.ToListAsync(cancellationToken), now.ToWholeMinute());
        }
    }

    /// <summary>Completes the observation and charges its time to the program.</summary>
    /// <param name="assignmentId">Identifier of the assignment.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The changed assignment, or null when it does not exist.</returns>
    public Task<AssignmentResponse?> CompleteAsync(int assignmentId, CancellationToken cancellationToken)
    {
        return ChangeAsync(assignmentId, CompleteBlockAsync, cancellationToken);

        static Task CompleteBlockAsync(OpenedPlan opened, ObservationBlock block, DateTimeOffset now)
        {
            block.Complete(opened.ProgramOf(block), now.ToWholeMinute());
            return Task.CompletedTask;
        }
    }

    /// <summary>Records the failure and removes the block from the plan.</summary>
    /// <param name="assignmentId">Identifier of the assignment.</param>
    /// <param name="userId">Identifier of the user who makes the change.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The changed assignment, or null when it does not exist.</returns>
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