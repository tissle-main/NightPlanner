using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NightPlanner.Api.Infrastructure;
using NightPlanner.Api.Infrastructure.Idempotency;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Planning;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Api.Features.Plans.Publish;

/// <summary>Publishes a draft and schedules its blocks.</summary>
/// <param name="thisDb">Database of the application.</param>
/// <param name="thisOpener">Opens the plans for a change.</param>
/// <param name="thisLoader">Loader of the planning data.</param>
/// <param name="thisReader">Reader of the data.</param>
/// <param name="thisIdempotency">Remembers the responses of requests.</param>
/// <param name="thisTimeProvider">Source of the current time.</param>
/// <param name="thisLogger">Logger to write to.</param>
internal sealed partial class PublishPlanHandler(
    AppDbContext thisDb,
    PlanOpener thisOpener,
    PlanningSnapshotLoader thisLoader,
    PlanReader thisReader,
    IdempotencyStore thisIdempotency,
    TimeProvider thisTimeProvider,
    ILogger<PublishPlanHandler> thisLogger
)
{
    #region Static
    /// <summary>Logs a published plan.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="planId">Identifier of the plan.</param>
    /// <param name="nightId">Identifier of the night.</param>
    /// <param name="assigned">Number of planned blocks.</param>
    [LoggerMessage(Level = LogLevel.Information, Message = "Published plan {PlanId} for night {NightId}: {Assigned} observation blocks scheduled")]
    private static partial void LogPublished(ILogger logger, Guid planId, int nightId, int assigned);

    /// <summary>Logs a draft rejected by the rules.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="planId">Identifier of the plan.</param>
    /// <param name="violations">Number of broken rules.</param>
    [LoggerMessage(Level = LogLevel.Information, Message = "Plan {PlanId} was not published: {Violations} rule violations")]
    private static partial void LogRejected(ILogger logger, Guid planId, int violations);
    #endregion

    #region Instance
    /// <summary>Throws when the night already has another published plan.</summary>
    /// <param name="opened">Plan to change, with everything the change needs.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Task that completes when the work is done.</returns>
    /// <exception cref="DomainException">The night already has a published plan.</exception>
    private async Task RequireNoPublishedPlanAsync(OpenedPlan opened, CancellationToken cancellationToken)
    {
        bool published = await thisDb.NightPlans.AnyAsync(
            predicate: p => p.NightId == opened.Night.Id && p.Id != opened.Plan.Id && p.Status == NightPlanStatus.Published,
            cancellationToken: cancellationToken
        );
        if(published)
        {
            throw new DomainException(PlanCodes.NightAlreadyPublished, "The night already has a published plan.", DomainErrorKind.Conflict);
        }
    }

    /// <summary>Checks the draft against the current data and publishes it.</summary>
    /// <param name="planId">Identifier of the plan.</param>
    /// <param name="userId">Identifier of the user who makes the change.</param>
    /// <param name="idempotent">Request with its idempotency key; null when it has none.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The published plan, or the reasons why it cannot be published.</returns>
    public async Task<PlanChangeOutcome> HandleAsync(
        Guid planId,
        string userId,
        IdempotentRequest? idempotent,
        CancellationToken cancellationToken
    )
    {
        //Leaving without a commit rolls everything back, the idempotency key included, so a rejected request can be repeated.
        await using IDbContextTransaction transaction = await thisDb.Database.BeginTransactionAsync(cancellationToken);
        PlanResponse? stored = await FindStoredAsync();
        if(stored is not null)
        {
            return PlanChangeOutcome.Changed(stored);
        }
        OpenedPlan? opened = await thisOpener.OpenAsync(planId, [], cancellationToken);
        if(opened is null)
        {
            return PlanChangeOutcome.NotFound;
        }
        DateTimeOffset now = thisTimeProvider.GetUtcNow();
        PlanVersion version = opened.Plan.Publish(now.ToWholeMinute(), userId);
        opened.Night.RequireNotEnded(now);
        await RequireNoPublishedPlanAsync(opened, cancellationToken);

        PlanningSnapshot snapshot = await thisLoader.LoadBlocksAsync(opened.Site, opened.Night, opened.Blocks.Keys.ToArray(), now, cancellationToken);
        IReadOnlyList<RuleViolation> violations = NightPlanChecker.Check(snapshot, opened.Plan.ToChecked());
        if(violations.Count > 0)
        {
            LogRejected(thisLogger, planId, violations.Count);
            return PlanChangeOutcome.Violated(violations);
        }
        foreach(ObservationBlock block in opened.Blocks.Values)
        {
            block.Schedule(opened.ProgramOf(block));
        }
        thisDb.PlanVersions.Add(version);
        await thisDb.SaveChangesAsync(cancellationToken);
        PlanResponse? response = await thisReader.ReadAsync(planId, cancellationToken);
        if(idempotent is not null)
        {
            await thisIdempotency.CompleteAsync(idempotent, response, cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
        LogPublished(thisLogger, planId, opened.Night.Id, opened.Blocks.Count);
        return PlanChangeOutcome.Changed(response!);

        async Task<PlanResponse?> FindStoredAsync()
        {
            return idempotent is null ? null : await thisIdempotency.FindOrBeginAsync<PlanResponse>(idempotent, cancellationToken);
        }
    }
    #endregion
}