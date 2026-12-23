using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Programs;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Api.Features.Plans;

internal sealed class PlanOpener(AppDbContext thisDb)
{
    private async Task<List<NightPlan>> LockPublishedAsync(IReadOnlyCollection<int> nightIds, CancellationToken cancellationToken)
    {
        //The same order of locks as for one plan, with the nights by identifier.
        await thisDb.LockNightsAsync(nightIds, cancellationToken);
        IQueryable<NightPlan> published = thisDb.NightPlans.Where(p => nightIds.Contains(p.NightId) && p.Status == NightPlanStatus.Published);
        return await published.OrderBy(p => p.NightId).ToListAsync(cancellationToken);
    }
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
    public async Task<IReadOnlyList<OpenedPlan>> OpenPublishedAsync(IReadOnlyCollection<int> nightIds, CancellationToken cancellationToken)
    {
        List<NightPlan> plans = await LockPublishedAsync(nightIds, cancellationToken);
        return await LoadAsync(plans, [], cancellationToken);
    }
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