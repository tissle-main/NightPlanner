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
        int[] blockIds = plan.Assignments.Select(a => a.ObservationBlockId).Union(extraBlockIds).ToArray();
        IQueryable<int> ownerIds = thisDb.ObservationBlocks.Where(o => blockIds.Contains(o.Id)).Select(o => o.ProgramId).Distinct();
        int[] programIds = await ownerIds.ToArrayAsync(cancellationToken);
        await thisDb.LockProgramsAsync(programIds, cancellationToken);

        IQueryable<ScienceProgram> owners = thisDb.Programs.Where(p => programIds.Contains(p.Id));
        Dictionary<int, ScienceProgram> programs = await owners.ToDictionaryAsync(p => p.Id, cancellationToken);
        IQueryable<ObservationBlock> named = thisDb.ObservationBlocks.Where(o => blockIds.Contains(o.Id));
        Dictionary<int, ObservationBlock> blocks = await named.ToDictionaryAsync(o => o.Id, cancellationToken);
        Night night = await thisDb.Nights.AsNoTracking().SingleAsync(n => n.Id == nightId, cancellationToken);
        Site site = await thisDb.Sites.AsNoTracking().SingleAsync(s => s.Id == night.SiteId, cancellationToken);
        return new OpenedPlan(plan, site, night, blocks, programs);
    }
}