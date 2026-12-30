using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Infrastructure.Paging;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Sites;
using NightPlanner.Planning.Scoring;

namespace NightPlanner.Api.Features.Plans;

/// <summary>Reads plans for responses.</summary>
/// <param name="thisDb">Database of the application.</param>
internal sealed class PlanReader(AppDbContext thisDb)
{
    /// <summary>Calculates the value of a stored plan.</summary>
    /// <param name="plan">Plan of the night.</param>
    /// <param name="night">Night with its installed instruments.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The value of the plan.</returns>
    private async Task<decimal> CalculateValueAsync(NightPlan plan, Night night, CancellationToken cancellationToken)
    {
        int[] blockIds = plan.Assignments.Select(a => a.ObservationBlockId).ToArray();
        Site site = await thisDb.Sites.AsNoTracking().SingleAsync(s => s.Id == night.SiteId, cancellationToken);
        var query = thisDb.ObservationBlocks.Where(o => blockIds.Contains(o.Id)).Join(
            inner: thisDb.Programs,
            outerKeySelector: o => o.ProgramId,
            innerKeySelector: p => (int?)p.Id,
            resultSelector: static (o, p) => new
            {
                p.Category,
                TimeCritical = o.EarliestStart != null || o.SeriesId != null,
                o.SubmittedAt,
                o.DurationMinutes,
            }
        );
        var blocks = await query.ToListAsync(cancellationToken);
        return ObservationScore.PlanValue(blocks.Select(b =>
        {
            DateOnly submittedOn = Night.DateOf(site, b.SubmittedAt);
            return (ObservationScore.Of(b.Category, b.TimeCritical, submittedOn, night.Date), b.DurationMinutes);
        }));
    }

    /// <summary>Returns which blocks of the plan are targets of opportunity.</summary>
    /// <param name="plan">Plan of the night.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Identifiers of the blocks that are targets of opportunity.</returns>
    private async Task<HashSet<int>> FindTargetsOfOpportunityAsync(NightPlan plan, CancellationToken cancellationToken)
    {
        int[] blockIds = plan.Assignments.Select(a => a.ObservationBlockId).ToArray();
        IQueryable<int> targets = thisDb.ObservationBlocks.Where(o => blockIds.Contains(o.Id) && o.ProgramId == null).Select(o => o.Id);
        return await targets.ToHashSetAsync(cancellationToken);
    }

    /// <summary>Reads the counts of the unplanned blocks and their first page.</summary>
    /// <param name="planId">Identifier of the plan.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The numbers of blocks by reason with the first page of the blocks.</returns>
    private async Task<UnscheduledResponse> ReadUnscheduledAsync(Guid planId, CancellationToken cancellationToken)
    {
        IQueryable<UnscheduledPlanBlock> unscheduled = thisDb.UnscheduledPlanBlocks.Where(u => u.PlanId == planId);
        var grouped = unscheduled.GroupBy(u => u.Reason).Select(g => new { Reason = g.Key, Count = g.Count() });
        var counts = await grouped.OrderBy(c => c.Reason).ToListAsync(cancellationToken);
        PageResponse<UnscheduledBlockResponse> first = await ReadUnscheduledPageAsync(
            planId: planId,
            reason: null,
            page: 1,
            pageSize: PageRequest.DefaultPageSize,
            cancellationToken: cancellationToken
        );
        return new UnscheduledResponse(
            CountsByReason: counts.ToDictionary(c => c.Reason, c => c.Count),
            Items: first.Items,
            Page: first.Page,
            PageSize: first.PageSize,
            Total: first.Total
        );
    }

    /// <summary>Reads a page of the unplanned blocks, optionally with one reason only.</summary>
    /// <param name="planId">Identifier of the plan.</param>
    /// <param name="reason">Code of the reason to filter by; null for all of them.</param>
    /// <param name="page">Page number, starting from one.</param>
    /// <param name="pageSize">Number of items on a page.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The page of the unplanned blocks.</returns>
    public async Task<PageResponse<UnscheduledBlockResponse>> ReadUnscheduledPageAsync(
        Guid planId,
        string? reason,
        int page,
        int pageSize,
        CancellationToken cancellationToken
    )
    {
        IQueryable<UnscheduledPlanBlock> unscheduled = thisDb.UnscheduledPlanBlocks.Where(u => u.PlanId == planId);
        if(reason is not null)
        {
            unscheduled = unscheduled.Where(u => u.Reason == reason);
        }
        int total = await unscheduled.CountAsync(cancellationToken);
        IQueryable<UnscheduledPlanBlock> paged = unscheduled.OrderBy(u => u.ObservationBlockId).Skip((page - 1) * pageSize).Take(pageSize);
        IQueryable<UnscheduledBlockResponse> projection = paged.Select(u => new UnscheduledBlockResponse(u.ObservationBlockId, u.Reason));
        List<UnscheduledBlockResponse> items = await projection.ToListAsync(cancellationToken);
        return new PageResponse<UnscheduledBlockResponse>(items, page, pageSize, total);
    }

    /// <summary>Reads a plan, or returns null when it does not exist.</summary>
    /// <param name="planId">Identifier of the plan.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The plan, or null when it does not exist.</returns>
    public async Task<PlanResponse?> ReadAsync(Guid planId, CancellationToken cancellationToken)
    {
        NightPlan? plan = await thisDb.NightPlans.AsNoTracking().SingleOrDefaultAsync(p => p.Id == planId, cancellationToken);
        if(plan is null)
        {
            return null;
        }
        Night night = await thisDb.Nights.AsNoTracking().SingleAsync(n => n.Id == plan.NightId, cancellationToken);
        HashSet<int> targets = await FindTargetsOfOpportunityAsync(plan, cancellationToken);
        IEnumerable<Assignment> ordered = plan.Assignments.OrderBy(a => a.Start).ThenBy(a => a.TelescopeId).ThenBy(a => a.ObservationBlockId);
        return new PlanResponse(
            PlanId: plan.Id,
            SiteId: night.SiteId,
            Night: night.Date,
            Status: plan.Status.ToString(),
            Strategy: plan.Strategy,
            Version: plan.LastVersion == 0 ? null : plan.LastVersion,
            PublishedAt: plan.PublishedAt,
            PlanValue: decimal.Round(await CalculateValueAsync(plan, night, cancellationToken), 2),
            Assignments: ordered.Select(
                a => new PlanAssignmentResponse(
                    AssignmentId: a.Id,
                    ObId: a.ObservationBlockId,
                    TelescopeId: a.TelescopeId,
                    InstrumentId: a.InstrumentId,
                    Start: a.Start,
                    End: a.End,
                    IsToo: targets.Contains(a.ObservationBlockId)
                )
            ).ToList(),
            Unscheduled: await ReadUnscheduledAsync(planId, cancellationToken),
            ElapsedMs: null,
            Optimization: null
        );
    }
}