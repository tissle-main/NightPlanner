using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Programs;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Api.Features.Plans;

/// <summary>Locks plans and loads them for a change.</summary>
/// <param name="thisDb">Database of the application.</param>
/// <remarks>All changes take locks in the same order, first nights and then programs, so they cannot block each other forever.</remarks>
internal sealed class PlanOpener(AppDbContext thisDb)
{
    /// <summary>Locks the nights and loads their published plans.</summary>
    /// <param name="nightIds">Identifiers of the nights.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The published plans of the nights; a night without one is left out.</returns>
    private async Task<List<NightPlan>> LockPublishedAsync(IReadOnlyCollection<int> nightIds, CancellationToken cancellationToken)
    {
        //The same order of locks as for one plan, with the nights by identifier.
        await thisDb.LockNightsAsync(nightIds, cancellationToken);
        IQueryable<NightPlan> published = thisDb.NightPlans.Where(p => nightIds.Contains(p.NightId) && p.Status == NightPlanStatus.Published);
        return await published.OrderBy(p => p.NightId).ToListAsync(cancellationToken);
    }

    /// <summary>Locks the programs of the blocks and loads everything that belongs to the plans.</summary>
    /// <param name="plans">Locked plans.</param>
    /// <param name="extraBlockIds">Blocks to load in addition to those of the plans.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The opened plans.</returns>
    private async Task<List<OpenedPlan>> LoadAsync(
        IReadOnlyList<NightPlan> plans,
        IReadOnlyCollection<int> extraBlockIds,
        CancellationToken cancellationToken
    )
    {
        int[] blockIds = plans.SelectMany(p => p.Assignments).Select(a => a.ObservationBlockId).Union(extraBlockIds).ToArray();
        IQueryable<ObservationBlock> owned = thisDb.ObservationBlocks.Where(o => blockIds.Contains(o.Id) && o.ProgramId != null);
        int[] programIds = await owned.Select(o => o.ProgramId!.Value).Distinct().ToArrayAsync(cancellationToken);
        await thisDb.LockProgramsAsync(programIds, cancellationToken);

        IQueryable<ScienceProgram> owners = thisDb.Programs.Where(p => programIds.Contains(p.Id));
        Dictionary<int, ScienceProgram> programs = await owners.ToDictionaryAsync(p => p.Id, cancellationToken);
        IQueryable<ObservationBlock> named = thisDb.ObservationBlocks.Where(o => blockIds.Contains(o.Id));
        Dictionary<int, ObservationBlock> blocks = await named.ToDictionaryAsync(o => o.Id, cancellationToken);

        List<OpenedPlan> opened = [];
        foreach(NightPlan plan in plans)
        {
            Night night = await thisDb.Nights.AsNoTracking().SingleAsync(n => n.Id == plan.NightId, cancellationToken);
            Site site = await thisDb.Sites.AsNoTracking().SingleAsync(s => s.Id == night.SiteId, cancellationToken);
            IEnumerable<int> ownIds = plan.Assignments.Select(a => a.ObservationBlockId).Union(extraBlockIds);
            opened.Add(new OpenedPlan(plan, site, night, ownIds.Where(blocks.ContainsKey).ToDictionary(id => id, id => blocks[id]), programs));
        }
        return opened;
    }

    /// <summary>Opens one plan with additional blocks; returns null when the plan does not exist.</summary>
    /// <param name="planId">Identifier of the plan.</param>
    /// <param name="extraBlockIds">Blocks to load in addition to those of the plans.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The opened plan, or null when it does not exist.</returns>
    public async Task<OpenedPlan?> OpenAsync(Guid planId, IReadOnlyCollection<int> extraBlockIds, CancellationToken cancellationToken)
    {
        //Locks first, then reads: under Read Committed the entities loaded after the locks are current until the transaction ends.
        //The order of locks is the night, then the programs by identifier. The night of a plan and the program of a block never change.
        IQueryable<int?> nightIds = thisDb.NightPlans.Where(p => p.Id == planId).Select(p => (int?)p.NightId);
        if(await nightIds.SingleOrDefaultAsync(cancellationToken) is not int nightId)
        {
            return null;
        }
        await thisDb.LockNightAsync(nightId, cancellationToken);
        NightPlan plan = await thisDb.NightPlans.SingleAsync(p => p.Id == planId, cancellationToken);
        List<OpenedPlan> opened = await LoadAsync([plan], extraBlockIds, cancellationToken);
        return opened[0];
    }

    /// <summary>Opens the published plans of the nights.</summary>
    /// <param name="nightIds">Identifiers of the nights.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The opened plans; a night without a published plan is left out.</returns>
    public async Task<IReadOnlyList<OpenedPlan>> OpenPublishedAsync(IReadOnlyCollection<int> nightIds, CancellationToken cancellationToken)
    {
        List<NightPlan> plans = await LockPublishedAsync(nightIds, cancellationToken);
        return await LoadAsync(plans, [], cancellationToken);
    }

    /// <summary>Opens the published plans of the nights for filling with any waiting blocks.</summary>
    /// <param name="nightIds">Identifiers of the nights.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The opened plans; a night without a published plan is left out.</returns>
    public async Task<IReadOnlyList<OpenedPlan>> OpenForReplanningAsync(IReadOnlyCollection<int> nightIds, CancellationToken cancellationToken)
    {
        List<NightPlan> plans = await LockPublishedAsync(nightIds, cancellationToken);
        if(plans.Count > 0)
        {
            //Any pending block can get the free time, and its program is not known until the plan is filled.
            await thisDb.LockAllProgramsAsync(cancellationToken);
        }
        return await LoadAsync(plans, [], cancellationToken);
    }
}