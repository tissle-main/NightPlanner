using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Consortium;

/// <summary>Splits the shared blocks and quotas between sites, so that the sites can be planned independently.</summary>
internal static class ConsortiumShares
{
    /// <summary>Gives every block to exactly one site that can observe it.</summary>
    /// <param name="sites">Plannings of all the sites.</param>
    /// <returns>The blocks of each site, in the order of the sites.</returns>
    private static List<PlanningBlock>[] SplitBlocks(IReadOnlyList<SitePlanning> sites)
    {
        ILookup<int, int> sitesOf = sites.Index().SelectMany(
            collectionSelector: s => s.Item.Placeable,
            resultSelector: static (int BlockId, int Site)((int Index, SitePlanning Item) site, PlanningBlock block) =>
            {
                return (block.Id, site.Index);
            }
        ).ToLookup(p => p.BlockId, p => p.Site);
        List<PlanningBlock>[] owned = sites.Select(s => s.Placeable.Where(b => !IsShared(b)).ToList()).ToArray();
        long[] demand = owned.Select(o => o.Sum(b => (long)b.DurationMinutes)).ToArray();

        //A block that several sites can observe goes to the one with the least demand for a telescope. Linked blocks can get to different
        //sites; the refill then gives the dependent block to the site that has planned its predecessor.
        Dictionary<int, PlanningBlock>[] placeable = sites.Select(s => s.Placeable.ToDictionary(b => b.Id)).ToArray();
        IOrderedEnumerable<IGrouping<int, int>> contested = sitesOf.Where(g => g.Count() > 1).OrderBy(g => g.Key);
        foreach(IGrouping<int, int> shared in contested)
        {
            int site = shared.OrderBy(DemandPerTelescope).ThenBy(s => s).First();
            PlanningBlock block = placeable[site][shared.Key];
            owned[site].Add(block);
            demand[site] += block.DurationMinutes;
        }
        return owned;

        bool IsShared(PlanningBlock block)
        {
            return sitesOf[block.Id].Count() > 1;
        }

        decimal DemandPerTelescope(int site)
        {
            return (decimal)demand[site] / sites[site].Snapshot.Telescopes.Count;
        }
    }

    /// <summary>Returns the blocks and the part of each quota that every site may use.</summary>
    /// <param name="sites">Plannings of all the sites.</param>
    /// <returns>The blocks and the part of each quota that every site may use.</returns>
    public static IReadOnlyList<SiteShare> Split(IReadOnlyList<SitePlanning> sites)
    {
        List<PlanningBlock>[] owned = SplitBlocks(sites);
        List<Dictionary<int, long>> demand = owned.Select(DemandByProgram).ToList();
        return sites.Select(ToShare).ToList();

        SiteShare ToShare(SitePlanning site, int index)
        {
            return new SiteShare(owned[index], site.Snapshot.Programs.Select(p => Limit(p, index)).ToList());
        }

        PlanningProgram Limit(PlanningProgram program, int index)
        {
            //Rounded down, so the shares never add up to more than the program has left. When there is enough time for the whole demand,
            //every share covers the demand of its site.
            long total = demand.Sum(d => d.GetValueOrDefault(program.Id));
            long own = demand[index].GetValueOrDefault(program.Id);
            return program with
            {
                RemainingMinutes = ShareOf(program.RemainingMinutes, own, total),
            };
        }

        static Dictionary<int, long> DemandByProgram(List<PlanningBlock> blocks)
        {
            return blocks.GroupBy(b => b.ProgramId!.Value).ToDictionary(g => g.Key, g => g.Sum(b => (long)b.DurationMinutes));
        }

        static int ShareOf(int minutes, long own, long total)
        {
            if(total == 0)
            {
                return 0;
            }
            return (int)(minutes * own / total);
        }
    }
}