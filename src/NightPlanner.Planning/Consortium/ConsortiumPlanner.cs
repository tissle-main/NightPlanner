using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Strategies;

namespace NightPlanner.Planning.Consortium;

public static class ConsortiumPlanner
{
    private static List<PlannedAssignment> AssignedElsewhere(SitePlanning[] sites, SitePlanning site)
    {
        return sites.Where(s => s != site).SelectMany(s => s.Assignments).ToList();
    }
    private static async Task<T[]> RunAsync<T>(int count, Func<int, CancellationToken, T> work, ParallelOptions options)
    {
        //Every result has a place of its own, so the order in which the sites are finished does not matter.
        T[] results = new T[count];
        await Parallel.ForEachAsync(
            source: Enumerable.Range(0, count),
            parallelOptions: options,
            body: ValueTask(int index, CancellationToken cancellationToken) =>
            {
                results[index] = work(index, cancellationToken);
                return ValueTask.CompletedTask;
            }
        );
        return results;
    }
    public static async Task<IReadOnlyList<SiteDraft>> BuildAsync(
        IReadOnlyList<SiteSnapshot> snapshots,
        string strategyName,
        bool optimizeOrder,
        int degreeOfParallelism,
        CancellationToken cancellationToken
    )
    {
        IPlanningStrategy strategy = PlanningStrategies.All.Single(s => s.Name == strategyName);
        List<SiteSnapshot> ordered = snapshots.OrderBy(s => s.SiteId).ToList();
        ParallelOptions options = new()
        {
            MaxDegreeOfParallelism = degreeOfParallelism,
            CancellationToken = cancellationToken,
        };
        SitePlanning[] sites = await RunAsync(
            count: ordered.Count,
            work: SitePlanning(int index, CancellationToken token) =>
            {
                return new SitePlanning(ordered[index], token);
            },
            options: options
        );

        //The sites get separate blocks and separate parts of the quotas, so they can be planned without looking at each other.
        IReadOnlyList<SiteShare> shares = ConsortiumShares.Split(sites);
        await Parallel.ForEachAsync(
            source: Enumerable.Range(0, sites.Length),
            parallelOptions: options,
            body: ValueTask(int index, CancellationToken token) =>
            {
                sites[index].Fill(shares[index], strategy, optimizeOrder, token);
                return ValueTask.CompletedTask;
            }
        );

        //One after another: what is left is shared. Later sites only take more of it, so nothing fits into the earlier plans afterwards.
        foreach(SitePlanning site in sites)
        {
            site.Refill(AssignedElsewhere(sites, site), cancellationToken);
        }
        List<PlannedAssignment>[] elsewhere = sites.Select(s => AssignedElsewhere(sites, s)).ToArray();
        return await RunAsync(
            count: sites.Length,
            work: SiteDraft(int index, CancellationToken token) =>
            {
                return sites[index].Finish(elsewhere[index], token);
            },
            options: options
        );
    }
}