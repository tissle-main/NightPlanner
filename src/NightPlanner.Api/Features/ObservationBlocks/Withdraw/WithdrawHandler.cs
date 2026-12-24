using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NightPlanner.Api.Infrastructure;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Programs;
using NightPlanner.Planning.Dependencies;

namespace NightPlanner.Api.Features.ObservationBlocks.Withdraw;

internal sealed partial class WithdrawHandler(AppDbContext thisDb, TimeProvider thisTimeProvider, ILogger<WithdrawHandler> thisLogger)
{
    #region Static
    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Withdrew observation block {ObservationBlockId} of program {ProgramId}: "
            + "{Cancelled} dependent blocks cancelled, {Minutes} minutes released"
    )]
    private static partial void LogWithdrawn(ILogger logger, int observationBlockId, int programId, int cancelled, int minutes);

    private static void Unassign(NightPlan plan, HashSet<int> blockIds)
    {
        List<int> assigned = plan.Assignments.Select(a => a.ObservationBlockId).Where(blockIds.Contains).ToList();
        foreach(int blockId in assigned)
        {
            plan.Unassign(blockId);
        }
    }
    #endregion

    #region Instance
    private async Task<int[]> FindCascadeAsync(int blockId, int programId, CancellationToken cancellationToken)
    {
        IQueryable<ObservationBlock> blocks = thisDb.ObservationBlocks.AsNoTracking().Where(o => o.ProgramId == programId);
        var programEdges = blocks.SelectMany(
            collectionSelector: o => o.Dependencies,
            resultSelector: static (o, d) => new { o.Id, d.PredecessorId }
        );
        var edges = await programEdges.ToListAsync(cancellationToken);
        ILookup<int, int> dependents = edges.ToLookup(e => e.PredecessorId, e => e.Id);
        return [blockId, ..DependentSearch.Find(blockId, id => dependents[id])];
    }
    private IQueryable<NightPlan> PublishedWith(int[] blockIds)
    {
        return thisDb.NightPlans.Where(p => p.Status == NightPlanStatus.Published && p.Assignments.Any(a => blockIds.Contains(a.ObservationBlockId)));
    }
    private async Task<WithdrawalResponse> WithdrawAsync(
        int blockId,
        int programId,
        int[] cascadeIds,
        string userId,
        CancellationToken cancellationToken
    )
    {
        ScienceProgram program = await thisDb.Programs.SingleAsync(p => p.Id == programId, cancellationToken);
        List<ObservationBlock> blocks = await thisDb.ObservationBlocks.Where(o => cascadeIds.Contains(o.Id)).ToListAsync(cancellationToken);
        List<NightPlan> plans = await PublishedWith(cascadeIds).ToListAsync(cancellationToken);

        Withdrawal withdrawal = WithdrawalCascade.Apply(blocks.Single(b => b.Id == blockId), blocks.Where(b => b.Id != blockId), program);
        int[] cancelledIds = withdrawal.Cancelled.Select(b => b.Id).Order().ToArray();
        HashSet<int> goneIds = [blockId, ..cancelledIds];
        DateTimeOffset now = thisTimeProvider.GetUtcNow().ToWholeMinute();
        foreach(NightPlan plan in plans)
        {
            IReadOnlyList<PlanVersionAssignment> previous = plan.CopyAssignments();
            Unassign(plan, goneIds);
            if(plan.RecordChange(previous, PlanVersionCause.Withdrawal, userId, now) is PlanVersion version)
            {
                thisDb.PlanVersions.Add(version);
            }
        }
        thisDb.AuditEntries.Add(new AuditEntry(userId, AuditAction.Withdrawal, programId, blockId, now));
        thisDb.AuditEntries.AddRange(cancelledIds.Select(
            id => new AuditEntry(userId, AuditAction.Cancellation, programId, id, now)
            {
                CauseBlockId = blockId,
            }
        ));
        await thisDb.SaveChangesAsync(cancellationToken);
        return new WithdrawalResponse(blockId, cancelledIds, Released());

        List<ReleasedMinutesResponse> Released()
        {
            return withdrawal.ReleasedMinutes == 0 ? [] : [new ReleasedMinutesResponse(programId, withdrawal.ReleasedMinutes)];
        }
    }
    public async Task<WithdrawalResponse> HandleAsync(int blockId, int programId, string userId, CancellationToken cancellationToken)
    {
        //Nights have to be locked before programs, as everywhere, but only the graph under the lock of the program tells which nights.
        //So the nights found in one attempt are locked first in the next one. The set only grows, so the attempts end.
        int[] lockedNightIds = [];
        while(true)
        {
            await using IDbContextTransaction transaction = await thisDb.Database.BeginTransactionAsync(cancellationToken);
            await thisDb.LockNightsAsync(lockedNightIds, cancellationToken);
            await thisDb.LockProgramAsync(programId, cancellationToken);
            int[] cascadeIds = await FindCascadeAsync(blockId, programId, cancellationToken);
            int[] nightIds = await PublishedWith(cascadeIds).Select(p => p.NightId).ToArrayAsync(cancellationToken);
            int[] missing = nightIds.Except(lockedNightIds).ToArray();
            if(missing.Length > 0)
            {
                lockedNightIds = [..lockedNightIds, ..missing];
                continue;
            }
            WithdrawalResponse response = await WithdrawAsync(blockId, programId, cascadeIds, userId, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            int released = response.ReleasedMinutes.Sum(r => r.Minutes);
            LogWithdrawn(thisLogger, blockId, programId, response.Cancelled.Count, released);
            return response;
        }
    }
    #endregion
}