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
    [LoggerMessage(Level = LogLevel.Information, Message = "Published plan {PlanId} for night {NightId}: {Assigned} observation blocks scheduled")]
    private static partial void LogPublished(ILogger logger, Guid planId, int nightId, int assigned);

    [LoggerMessage(Level = LogLevel.Information, Message = "Plan {PlanId} was not published: {Violations} rule violations")]
    private static partial void LogRejected(ILogger logger, Guid planId, int violations);
    #endregion

    #region Instance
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