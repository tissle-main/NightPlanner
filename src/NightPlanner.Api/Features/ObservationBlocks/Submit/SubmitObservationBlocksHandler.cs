using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Api.Features.ObservationBlocks.Submit;

/// <summary>Saves a batch of blocks with their dependencies, all or none.</summary>
/// <param name="thisDb">Database of the application.</param>
/// <param name="thisTimeProvider">Source of the current time.</param>
/// <param name="thisLogger">Logger to write to.</param>
internal sealed partial class SubmitObservationBlocksHandler(
    AppDbContext thisDb,
    TimeProvider thisTimeProvider,
    ILogger<SubmitObservationBlocksHandler> thisLogger
)
{
    #region Static
    /// <summary>Logs the number of submitted blocks.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="count">Number of submitted blocks.</param>
    /// <param name="programId">Identifier of the program.</param>
    [LoggerMessage(Level = LogLevel.Information, Message = "Submitted {Count} observation blocks to program {ProgramId}")]
    private static partial void LogSubmitted(ILogger logger, int count, int programId);

    /// <summary>Returns the path of a block in the request, for error messages.</summary>
    /// <param name="index">Zero-based position of the block in the request.</param>
    /// <returns>The path of a block in the request, for error messages.</returns>
    private static string Path(int index)
    {
        return FormattableString.Invariant($"observationBlocks[{index}]");
    }

    /// <summary>Sets the dependencies of the new blocks and collects the errors.</summary>
    /// <param name="items">Blocks of the batch.</param>
    /// <param name="blocks">New blocks in the order of the request; null for an invalid one.</param>
    /// <param name="existing">Existing predecessors by identifier.</param>
    /// <param name="errors">Errors by the position of the block; new ones are added here.</param>
    private static void Link(
        IReadOnlyList<NewObservationBlock> items,
        ObservationBlock?[] blocks,
        Dictionary<int, ObservationBlock> existing,
        SortedDictionary<int, RequestError> errors
    )
    {
        IEnumerable<(int Index, NewObservationBlock Item)> keyed = items.Index().Where(p => p.Item.ClientKey is not null);
        Dictionary<string, int> indexByKey = keyed.ToDictionary(p => p.Item.ClientKey!, p => p.Index, StringComparer.Ordinal);

        for(int i = 0; i < items.Count; i++)
        {
            if(blocks[i] is not ObservationBlock block)
            {
                continue;
            }
            if(items[i].Dependencies is not { Count: > 0 } dependencies)
            {
                continue;
            }
            List<Predecessor> predecessors = [];
            foreach(NewDependency dependency in dependencies)
            {
                if(dependency.ClientKey is string key)
                {
                    //A block that could not be built already has its own error.
                    if(blocks[indexByKey[key]] is ObservationBlock sibling)
                    {
                        predecessors.Add(new Predecessor(sibling, dependency.LagMinutes));
                    }
                }
                else if(existing.TryGetValue(dependency.ObservationBlockId!.Value, out ObservationBlock? found))
                {
                    predecessors.Add(new Predecessor(found, dependency.LagMinutes));
                }
                else
                {
                    errors.TryAdd(i, new RequestError(
                        Path: $"{Path(i)}.dependencies",
                        Code: ObservationBlockCodes.PredecessorNotFound,
                        Message: FormattableString.Invariant($"Observation block {dependency.ObservationBlockId} was not found.")
                    ));
                }
            }
            try
            {
                block.ReplaceDependencies(predecessors);
            }
            catch(DomainException exception)
            {
                errors.TryAdd(i, new RequestError($"{Path(i)}.dependencies", exception.Code, exception.Message));
            }
        }
    }
    #endregion

    #region Instance
    /// <summary>Creates the blocks; an invalid one is left null and its error is collected.</summary>
    /// <param name="programId">Identifier of the program.</param>
    /// <param name="items">Blocks of the batch.</param>
    /// <param name="errors">Errors by the position of the block; new ones are added here.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The new blocks in the order of the request, with null in place of the invalid ones.</returns>
    private async Task<ObservationBlock?[]> BuildAsync(
        int programId,
        IReadOnlyList<NewObservationBlock> items,
        SortedDictionary<int, RequestError> errors,
        CancellationToken cancellationToken
    )
    {
        List<int> requestedTargetIds = items.Select(i => i.TargetId!.Value).Distinct().ToList();
        IQueryable<int> knownTargetIds = thisDb.Targets.Where(t => requestedTargetIds.Contains(t.Id)).Select(t => t.Id);
        HashSet<int> targetIds = await knownTargetIds.ToHashSetAsync(cancellationToken);
        List<Instrument> instruments = await thisDb.Instruments.AsNoTracking().ToListAsync(cancellationToken);
        DateTimeOffset now = thisTimeProvider.GetUtcNow();
        DateTimeOffset submittedAt = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMinute));

        ObservationBlock?[] blocks = new ObservationBlock?[items.Count];
        for(int i = 0; i < items.Count; i++)
        {
            NewObservationBlock item = items[i];
            if(!targetIds.Contains(item.TargetId!.Value))
            {
                errors.Add(i, new RequestError(
                    Path: $"{Path(i)}.targetId",
                    Code: ObservationBlockCodes.TargetNotFound,
                    Message: FormattableString.Invariant($"Target {item.TargetId} was not found.")
                ));
                continue;
            }
            try
            {
                ObservationBlock block = new(
                    programId: programId,
                    targetId: item.TargetId.Value,
                    durationMinutes: item.DurationMinutes!.Value,
                    requiredCapabilities: item.RequiredCapabilities!,
                    maxCloudCover: item.MaxCloudCover!.Value,
                    maxSeeing: item.MaxSeeing!.Value,
                    earliestStart: item.EarliestStart,
                    latestStart: item.LatestStart,
                    submittedAt: submittedAt,
                    maxMoonIllumination: item.MaxMoonIllumination,
                    minMoonDistanceDeg: item.MinMoonDistanceDeg
                );
                block.RequireCoveredBy(instruments);
                blocks[i] = block;
            }
            catch(DomainException exception)
            {
                errors.Add(i, new RequestError(Path(i), exception.Code, exception.Message));
            }
        }
        return blocks;
    }

    /// <summary>Loads the existing blocks that the new ones depend on.</summary>
    /// <param name="items">Blocks of the batch.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The existing blocks that the new ones depend on.</returns>
    private async Task<Dictionary<int, ObservationBlock>> LoadExistingPredecessorsAsync(
        IReadOnlyList<NewObservationBlock> items,
        CancellationToken cancellationToken
    )
    {
        IEnumerable<NewDependency> dependencies = items.SelectMany(i => i.Dependencies ?? []);
        IEnumerable<NewDependency> onExisting = dependencies.Where(d => d.ObservationBlockId is not null);
        List<int> existingIds = onExisting.Select(d => d.ObservationBlockId!.Value).Distinct().ToList();
        IQueryable<ObservationBlock> named = thisDb.ObservationBlocks.Where(o => existingIds.Contains(o.Id));
        return await named.ToDictionaryAsync(o => o.Id, cancellationToken);
    }

    /// <summary>Saves the batch or returns all its errors.</summary>
    /// <param name="programId">Identifier of the program.</param>
    /// <param name="items">Blocks of the batch.</param>
    /// <param name="userId">Identifier of the user who makes the change.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The saved blocks, or the errors.</returns>
    public async Task<SubmissionOutcome> HandleAsync(
        int programId,
        IReadOnlyList<NewObservationBlock> items,
        string userId,
        CancellationToken cancellationToken
    )
    {
        //The batch is atomic: with any error the transaction is disposed without a commit. The blocks that can be built
        //are still saved first, so that their dependencies are checked and all errors are reported together.
        await using IDbContextTransaction transaction = await thisDb.Database.BeginTransactionAsync(cancellationToken);
        await thisDb.LockProgramAsync(programId, cancellationToken);
        SortedDictionary<int, RequestError> errors = [];
        ObservationBlock?[] blocks = await BuildAsync(programId, items, errors, cancellationToken);
        //Loaded before the insert: a guessed ID of a block of this batch must not resolve, or it could close a cycle.
        Dictionary<int, ObservationBlock> existing = await LoadExistingPredecessorsAsync(items, cancellationToken);
        thisDb.ObservationBlocks.AddRange(blocks.OfType<ObservationBlock>());
        await thisDb.SaveChangesAsync(cancellationToken);
        Link(items, blocks, existing, errors);
        if(errors.Count > 0)
        {
            return new SubmissionOutcome([], errors.Values.ToList());
        }
        thisDb.AuditEntries.AddRange(blocks.OfType<ObservationBlock>().Select(
            b => new AuditEntry(userId, AuditAction.Submission, programId, b.Id, b.SubmittedAt)
        ));
        await thisDb.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        LogSubmitted(thisLogger, items.Count, programId);
        List<SubmittedObservationBlock> submitted = items.Select(
            selector: SubmittedObservationBlock(NewObservationBlock item, int i) =>
            {
                return new SubmittedObservationBlock(item.ClientKey, blocks[i]!.Id);
            }
        ).ToList();
        return new SubmissionOutcome(submitted, []);
    }

    #endregion
}