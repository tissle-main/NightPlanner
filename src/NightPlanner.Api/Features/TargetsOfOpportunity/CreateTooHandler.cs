using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NightPlanner.Api.Features.Plans;
using NightPlanner.Api.Infrastructure;
using NightPlanner.Api.Infrastructure.Idempotency;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Planning;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.TargetsOfOpportunity;

namespace NightPlanner.Api.Features.TargetsOfOpportunity;

internal sealed partial class CreateTooHandler(
    AppDbContext thisDb,
    PlanOpener thisOpener,
    PlanningSnapshotLoader thisLoader,
    IdempotencyStore thisIdempotency,
    TimeProvider thisTimeProvider,
    ILogger<CreateTooHandler> thisLogger
)
{
    #region Static
    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Placed target of opportunity {ObservationBlockId} in plan {PlanId} on telescope {TelescopeId}: "
            + "{Displaced} displaced, {Replaced} of them placed again, {ElapsedMs} ms"
    )]
    private static partial void LogPlaced(
        ILogger logger,
        int observationBlockId,
        Guid planId,
        int telescopeId,
        int displaced,
        int replaced,
        double elapsedMs
    );

    [LoggerMessage(Level = LogLevel.Information, Message = "No place for a target of opportunity at site {SiteId}, nights considered: {Nights}")]
    private static partial void LogRejected(ILogger logger, int siteId, int nights);

    private static void Displace(IReadOnlyList<DisplacedAssignment> displaced, OpenedPlan opened)
    {
        //All of them first: the quota released by one block may be needed to schedule another one again.
        foreach(DisplacedAssignment assignment in displaced)
        {
            ObservationBlock block = opened.Blocks[assignment.Previous.BlockId];
            block.ReturnToPending(opened.ProgramOf(block), ReturnReason.Preempted);
        }
        foreach(DisplacedAssignment assignment in displaced)
        {
            ObservationBlock block = opened.Blocks[assignment.Previous.BlockId];
            if(assignment.Replacement is not DraftAssignment replacement)
            {
                opened.Plan.Unassign(block.Id);
                continue;
            }
            block.Schedule(opened.ProgramOf(block));
            opened.Plan.Move(block.Id, replacement.TelescopeId, replacement.InstrumentId, replacement.Start, replacement.End);
        }
    }
    #endregion

    #region Instance
    private async Task<List<Night>> FindNightsAsync(int siteId, ObservationBlock block, DateTimeOffset now, CancellationToken cancellationToken)
    {
        DateTimeOffset deadline = block.LatestStart!.Value.AddMinutes(block.DurationMinutes);
        IQueryable<Night> nights = thisDb.Nights.AsNoTracking().Where(
            n => n.SiteId == siteId && n.End > now && n.End > block.EarliestStart && n.Start < deadline
        );
        return await nights.OrderBy(n => n.Start).ToListAsync(cancellationToken);
    }
    private async Task<List<PublishedNight>> LoadNightsAsync(
        IReadOnlyList<OpenedPlan> plans,
        int targetId,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        //The snapshots have only the targets of planned blocks, and the new block is not among them yet.
        IQueryable<PlanningTarget> targets = thisDb.Targets.Where(t => t.Id == targetId).Select(
            t => new PlanningTarget(t.Id, t.RightAscensionDeg, t.DeclinationDeg)
        );
        PlanningTarget target = await targets.SingleAsync(cancellationToken);
        List<PublishedNight> nights = [];
        foreach(OpenedPlan opened in plans)
        {
            PlanningSnapshot snapshot = await thisLoader.LoadBlocksAsync(
                site: opened.Site,
                night: opened.Night,
                blockIds: opened.Blocks.Keys.ToArray(),
                now: now,
                cancellationToken: cancellationToken
            );
            PlanningSnapshot withTarget = snapshot with
            {
                Targets = snapshot.Targets.Union([target]).ToList(),
            };
            nights.Add(new PublishedNight(withTarget, opened.Plan.ToChecked()));
        }
        return nights;
    }
    private async Task<List<TelescopeRejection>> RejectWithoutPlanAsync(
        int siteId,
        List<Night> nights,
        IReadOnlyList<OpenedPlan> plans,
        CancellationToken cancellationToken
    )
    {
        IQueryable<int> ids = thisDb.Telescopes.Where(t => t.SiteId == siteId).OrderBy(t => t.Id).Select(t => t.Id);
        int[] telescopeIds = await ids.ToArrayAsync(cancellationToken);
        if(nights.Count == 0)
        {
            return telescopeIds.Select(id => new TelescopeRejection(NightDate: null, id, UnscheduledReasons.NotVisible)).ToList();
        }
        HashSet<int> planned = plans.Select(p => p.Night.Id).ToHashSet();
        IEnumerable<TelescopeRejection> rejections = nights.Where(n => !planned.Contains(n.Id)).SelectMany(
            collectionSelector: _ => telescopeIds,
            resultSelector: static TelescopeRejection(Night night, int id) =>
            {
                return new TelescopeRejection(night.Date, id, RejectionReasons.NoPublishedPlan);
            }
        );
        return rejections.ToList();
    }
    public async Task<TooOutcome> HandleAsync(
        int siteId,
        CreateTooRequest request,
        string userId,
        IdempotentRequest? idempotent,
        CancellationToken cancellationToken
    )
    {
        //Leaving without a commit rolls everything back, the idempotency key included, so a rejected request can be repeated.
        await using IDbContextTransaction transaction = await thisDb.Database.BeginTransactionAsync(cancellationToken);
        if(idempotent is not null)
        {
            TooResponse? stored = await thisIdempotency.FindOrBeginAsync<TooResponse>(idempotent, cancellationToken);
            if(stored is not null)
            {
                return new TooOutcome(stored, []);
            }
        }
        ObservationBlock block = ObservationBlock.CreateTargetOfOpportunity(
            targetId: request.TargetId!.Value,
            durationMinutes: request.DurationMinutes!.Value,
            requiredCapabilities: request.RequiredCapabilities!,
            maxCloudCover: request.MaxCloudCover!.Value,
            maxSeeing: request.MaxSeeing!.Value,
            windowStart: request.WindowStart!.Value,
            deadline: request.Deadline!.Value,
            submittedAt: thisTimeProvider.GetUtcNow().ToWholeMinute(),
            maxMoonIllumination: request.MaxMoonIllumination,
            minMoonDistanceDeg: request.MinMoonDistanceDeg
        );
        List<Night> nights = await FindNightsAsync(siteId, block, thisTimeProvider.GetUtcNow(), cancellationToken);
        IReadOnlyList<OpenedPlan> plans = await thisOpener.OpenPublishedAsync(nights.Select(n => n.Id).ToArray(), cancellationToken);

        //Read again after the locks: the wait can be long enough for another block to start.
        DateTimeOffset now = thisTimeProvider.GetUtcNow();
        List<PublishedNight> published = await LoadNightsAsync(plans, block.TargetId, now, cancellationToken);
        long started = thisTimeProvider.GetTimestamp();
        OpportunityOutcome outcome = OpportunityPlanner.Plan(published, block.ToPlanning(), cancellationToken);
        TimeSpan elapsed = thisTimeProvider.GetElapsedTime(started);
        if(outcome.Placement is not OpportunityPlacement placement)
        {
            List<TelescopeRejection> withoutPlan = await RejectWithoutPlanAsync(siteId, nights, plans, cancellationToken);
            LogRejected(thisLogger, siteId, nights.Count);
            IEnumerable<TelescopeRejection> all = outcome.Rejections.Concat(withoutPlan);
            return new TooOutcome(Created: null, all.OrderBy(r => r.NightDate).ThenBy(r => r.TelescopeId).ToList());
        }

        OpenedPlan opened = plans.Single(p => p.Night.Date == placement.NightDate);
        IReadOnlyList<PlanVersionAssignment> previous = opened.Plan.CopyAssignments();
        Displace(placement.Displaced, opened);
        block.Schedule(program: null);
        thisDb.ObservationBlocks.Add(block);
        await thisDb.SaveChangesAsync(cancellationToken);
        DraftAssignment place = placement.Assignment;
        opened.Plan.Assign(block.Id, place.TelescopeId, place.InstrumentId, place.Start, place.End);
        if(opened.Plan.RecordChange(previous, PlanVersionCause.Opportunity, userId, now.ToWholeMinute()) is PlanVersion version)
        {
            thisDb.PlanVersions.Add(version);
        }
        await thisDb.SaveChangesAsync(cancellationToken);

        TooResponse response = placement.ToResponse(block.Id, opened.Plan.Id, siteId);
        if(idempotent is not null)
        {
            await thisIdempotency.CompleteAsync(idempotent, response, cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
        int replaced = placement.Displaced.Count(d => d.Replacement is not null);
        LogPlaced(
            logger: thisLogger,
            observationBlockId: block.Id,
            planId: opened.Plan.Id,
            telescopeId: place.TelescopeId,
            displaced: placement.Displaced.Count,
            replaced: replaced,
            elapsedMs: elapsed.TotalMilliseconds
        );
        return new TooOutcome(response, []);
    }
    #endregion
}