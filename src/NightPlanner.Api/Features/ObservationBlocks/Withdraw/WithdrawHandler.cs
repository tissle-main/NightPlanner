using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Features.Plans;
using NightPlanner.Api.Infrastructure;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Programs;
using NightPlanner.Planning.Dependencies;

namespace NightPlanner.Api.Features.ObservationBlocks.Withdraw;

/// <summary>Withdraws a block, cancels its dependents and removes them all from the plans.</summary>
/// <param name="thisDb">Database of the application.</param>
/// <param name="thisPublished">Changes blocks that are in published plans.</param>
/// <param name="thisTimeProvider">Source of the current time.</param>
/// <param name="thisLogger">Logger to write to.</param>
internal sealed partial class WithdrawHandler(
    AppDbContext thisDb,
    PublishedBlocks thisPublished,
    TimeProvider thisTimeProvider,
    ILogger<WithdrawHandler> thisLogger
)
{
    #region Static
    /// <summary>Logs a withdrawal with its consequences.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="observationBlockId">Identifier of the observation block.</param>
    /// <param name="programId">Identifier of the program.</param>
    /// <param name="cancelled">Number of cancelled blocks.</param>
    /// <param name="minutes">Number of minutes returned to the program.</param>
    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Withdrew observation block {ObservationBlockId} of program {ProgramId}: "
            + "{Cancelled} dependent blocks cancelled, {Minutes} minutes released"
    )]
    private static partial void LogWithdrawn(ILogger logger, int observationBlockId, int programId, int cancelled, int minutes);
    #endregion

    #region Instance
    /// <summary>Returns the block with all its direct and indirect dependents.</summary>
    /// <param name="blockId">Identifier of the observation block.</param>
    /// <param name="programId">Identifier of the program.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The block with all its direct and indirect dependents.</returns>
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

    /// <summary>Withdraws the blocks that are already locked.</summary>
    /// <param name="blockId">Identifier of the observation block.</param>
    /// <param name="programId">Identifier of the program.</param>
    /// <param name="cascadeIds">Identifiers of the block and all its dependents.</param>
    /// <param name="userId">Identifier of the user who makes the change.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The withdrawn and cancelled blocks with the released minutes.</returns>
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

        Withdrawal withdrawal = WithdrawalCascade.Apply(blocks.Single(b => b.Id == blockId), blocks.Where(b => b.Id != blockId), program);
        int[] cancelledIds = withdrawal.Cancelled.Select(b => b.Id).Order().ToArray();
        HashSet<int> goneIds = [blockId, ..cancelledIds];
        DateTimeOffset now = thisTimeProvider.GetUtcNow().ToWholeMinute();
        await thisPublished.RemoveAsync(goneIds, PlanVersionCause.Withdrawal, userId, now, cancellationToken);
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

    /// <summary>Locks everything concerned and withdraws the block.</summary>
    /// <param name="blockId">Identifier of the observation block.</param>
    /// <param name="programId">Identifier of the program.</param>
    /// <param name="userId">Identifier of the user who makes the change.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The withdrawn and cancelled blocks with the released minutes.</returns>
    public async Task<WithdrawalResponse> HandleAsync(int blockId, int programId, string userId, CancellationToken cancellationToken)
    {
        WithdrawalResponse response = await thisPublished.ChangeLockedAsync(
            programId: programId,
            findBlocksAsync: Task<int[]>() => FindCascadeAsync(blockId, programId, cancellationToken),
            changeAsync: ids => WithdrawAsync(blockId, programId, ids, userId, cancellationToken),
            cancellationToken: cancellationToken
        );
        int releasedMinutes = response.ReleasedMinutes.Sum(r => r.Minutes);
        LogWithdrawn(thisLogger, blockId, programId, response.Cancelled.Count, releasedMinutes);
        return response;
    }
    #endregion
}