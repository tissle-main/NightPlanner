using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NightPlanner.Api.Features.Audit;
using NightPlanner.Api.Infrastructure;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Planning.Dependencies;

namespace NightPlanner.Api.Features.ObservationBlocks.ChangeDependencies;

/// <summary>Replaces the dependencies of a block and keeps the graph free of cycles.</summary>
/// <param name="thisDb">Database of the application.</param>
/// <param name="thisTimeProvider">Source of the current time.</param>
/// <param name="thisLogger">Logger to write to.</param>
internal sealed partial class ChangeDependenciesHandler(
    AppDbContext thisDb,
    TimeProvider thisTimeProvider,
    ILogger<ChangeDependenciesHandler> thisLogger
)
{
    #region Static
    /// <summary>Logs changed dependencies.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="observationBlockId">Identifier of the observation block.</param>
    [LoggerMessage(Level = LogLevel.Information, Message = "Changed the dependencies of observation block {ObservationBlockId}")]
    private static partial void LogChanged(ILogger logger, int observationBlockId);
    #endregion

    #region Instance
    /// <summary>Returns the cycle that the new dependencies would create, or null when there is none.</summary>
    /// <param name="blockId">Identifier of the observation block.</param>
    /// <param name="programId">Identifier of the program.</param>
    /// <param name="predecessorIds">Identifiers of the new predecessors.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The cycle that the new dependencies would create, or null when there is none.</returns>
    private async Task<IReadOnlyList<string>?> FindCycleAsync(
        int blockId,
        int programId,
        int[] predecessorIds,
        CancellationToken cancellationToken
    )
    {
        //The stored graph is acyclic, so a new cycle has to pass through the changed block.
        IQueryable<ObservationBlock> blocks = thisDb.ObservationBlocks.AsNoTracking().Where(o => o.ProgramId == programId);
        var programEdges = blocks.SelectMany(
            collectionSelector: o => o.Dependencies,
            resultSelector: static (o, d) => new { o.Id, d.PredecessorId }
        );
        var edges = await programEdges.OrderBy(e => e.Id).ThenBy(e => e.PredecessorId).ToListAsync(cancellationToken);
        Dictionary<int, int[]> predecessors = edges.GroupBy(e => e.Id, e => e.PredecessorId).ToDictionary(g => g.Key, g => g.ToArray());
        predecessors[blockId] = predecessorIds;
        IReadOnlyList<int>? cycle = DependencyCycle.Find([blockId], id => predecessors.GetValueOrDefault(id) ?? []);
        return cycle?.Select(id => id.ToString(CultureInfo.InvariantCulture)).ToList();
    }

    /// <summary>Replaces the dependencies or returns the reasons why it is not possible.</summary>
    /// <param name="blockId">Identifier of the observation block.</param>
    /// <param name="programId">Identifier of the program.</param>
    /// <param name="requested">All the new dependencies.</param>
    /// <param name="userId">Identifier of the user who makes the change.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The errors or the cycle that did not allow the change; empty after a success.</returns>
    public async Task<DependencyChangeOutcome> HandleAsync(
        int blockId,
        int programId,
        IReadOnlyList<RequestedDependency> requested,
        string userId,
        CancellationToken cancellationToken
    )
    {
        await using IDbContextTransaction transaction = await thisDb.Database.BeginTransactionAsync(cancellationToken);
        await thisDb.LockProgramAsync(programId, cancellationToken);
        ObservationBlock block = await thisDb.ObservationBlocks.SingleAsync(o => o.Id == blockId, cancellationToken);
        int[] predecessorIds = requested.Select(d => d.ObservationBlockId!.Value).ToArray();
        IQueryable<ObservationBlock> named = thisDb.ObservationBlocks.Where(o => predecessorIds.Contains(o.Id));
        Dictionary<int, ObservationBlock> found = await named.ToDictionaryAsync(o => o.Id, cancellationToken);
        List<RequestError> errors = MissingPredecessors(predecessorIds, found);
        if(errors.Count > 0)
        {
            return new DependencyChangeOutcome(errors, Cycle: null);
        }
        if(await FindCycleAsync(blockId, programId, predecessorIds, cancellationToken) is IReadOnlyList<string> cycle)
        {
            return new DependencyChangeOutcome([], cycle);
        }
        IReadOnlyList<DependencyResponse> before = DependencyChange.Copy(block.Dependencies);
        block.ReplaceDependencies(requested.Select(d => new Predecessor(found[d.ObservationBlockId!.Value], d.LagMinutes)));
        DateTimeOffset now = thisTimeProvider.GetUtcNow().ToWholeMinute();
        thisDb.AuditEntries.Add(new AuditEntry(userId, AuditAction.DependencyChange, programId, blockId, now)
        {
            Details = new DependencyChange(before, DependencyChange.Copy(block.Dependencies)).ToDetails(),
        });
        await thisDb.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        LogChanged(thisLogger, blockId);
        return new DependencyChangeOutcome([], Cycle: null);

        static List<RequestError> MissingPredecessors(int[] ids, Dictionary<int, ObservationBlock> found)
        {
            List<RequestError> missing = [];
            for(int i = 0; i < ids.Length; i++)
            {
                if(!found.ContainsKey(ids[i]))
                {
                    missing.Add(new RequestError(
                        Path: FormattableString.Invariant($"dependencies[{i}].observationBlockId"),
                        Code: ObservationBlockCodes.PredecessorNotFound,
                        Message: FormattableString.Invariant($"Observation block {ids[i]} was not found.")
                    ));
                }
            }
            return missing;
        }
    }
    #endregion
}