using System.Globalization;
using NightPlanner.Planning;
using NightPlanner.Planning.Ordering;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.Strategies;
using NightPlanner.Planning.Tests.Fakes;

namespace NightPlanner.Benchmarks;

internal static class OrderComparison
{
    private const int MaxExhaustive = 9;

    private static IEnumerable<OrderGap> CompareWithExhaustive(PlanningSnapshot snapshot, IPlanningStrategy strategy)
    {
        PlanState plan = new(new NightConditions(snapshot));
        PlacementSearch search = new(RuleSet.Standard, plan);
        strategy.Fill(plan, search, CancellationToken.None);
        Dictionary<int, int> before = snapshot.Telescopes.ToDictionary(t => t.Id, t => PlanOverhead.MinutesOn(t.Id, plan, RuleSet.Standard));
        new OrderOptimizer(RuleSet.Standard, plan, search).Reorder(CancellationToken.None);
        foreach(int id in Comparable())
        {
            yield return new OrderGap(
                Assignments: plan.OnTelescope(id).Count,
                Before: before[id],
                Reordered: PlanOverhead.MinutesOn(id, plan, RuleSet.Standard),
                Smallest: ExhaustiveOrder.FindSmallestOverhead(plan, id)
            );
        }

        IEnumerable<int> Comparable()
        {
            return before.Keys.Where(t => plan.OnTelescope(t).Count is > 1 and <= MaxExhaustive);
        }
    }
    private static void PrintGaps(TextWriter output, IReadOnlyList<PlanningSnapshot> nights)
    {
        output.WriteLine("| Strategy | Assignments | Telescope nights | Before | Reordered | Exhaustive | Mean gap | Max gap | Optimal |");
        output.WriteLine("|---|---|---|---|---|---|---|---|---|");
        foreach(IPlanningStrategy strategy in PlanningStrategies.All)
        {
            List<OrderGap> gaps = nights.AsParallel().SelectMany(n => CompareWithExhaustive(n, strategy)).ToList();
            foreach(IGrouping<string, OrderGap> group in BySize(gaps))
            {
                PrintGap(strategy.Name, group.Key, group.ToList());
            }
            PrintGap(strategy.Name, "2-9", gaps);
        }

        static IEnumerable<IGrouping<string, OrderGap>> BySize(List<OrderGap> gaps)
        {
            return gaps.GroupBy(g => g.Assignments <= 5 ? "2-5" : "6-9").OrderBy(g => g.Key);
        }

        void PrintGap(string strategy, string size, List<OrderGap> gaps)
        {
            double optimal = 100d * gaps.Count(g => g.Minutes == 0) / gaps.Count;
            int before = gaps.Sum(g => g.Before);
            int reordered = gaps.Sum(g => g.Reordered);
            int smallest = gaps.Sum(g => g.Smallest);
            output.Write(string.Create(
                provider: CultureInfo.InvariantCulture,
                handler: $"| {strategy} | {size} | {gaps.Count} | {before} | {reordered} | {smallest} "
            ));
            output.WriteLine(string.Create(
                provider: CultureInfo.InvariantCulture,
                handler: $"| {gaps.Average(g => g.Minutes):F2} | {gaps.Max(g => g.Minutes)} | {optimal:F1} % |"
            ));
        }
    }
    private static void PrintNights(TextWriter output, string title, IReadOnlyList<PlanningSnapshot> nights)
    {
        foreach(string strategy in PlanningStrategies.Names)
        {
            List<NightPlanDraft> drafts = nights.AsParallel().Select(
                n => NightPlanBuilder.Build(n, strategy, optimizeOrder: true, CancellationToken.None)
            ).ToList();
            List<OrderOptimization> results = drafts.Select(d => d.Optimization!).ToList();
            int before = results.Sum(r => r.OverheadMinutesBefore);
            int reordered = results.Sum(r => r.OverheadMinutesReordered);
            int after = results.Sum(r => r.OverheadMinutesAfter);
            string overhead = string.Create(CultureInfo.InvariantCulture, $"{before} | {reordered} | {after}");
            string value = string.Create(
                provider: CultureInfo.InvariantCulture,
                handler: $"{results.Sum(r => r.PlanValueBefore):F1} | {results.Sum(r => r.PlanValueAfter):F1}"
            );
            output.WriteLine($"| {title} | {strategy} | {overhead} | {value} |");
        }
    }
    public static void Print(TextWriter output)
    {
        output.WriteLine("| Nights | Strategy | Overhead before | Reordered | After | PlanValue before | After |");
        output.WriteLine("|---|---|---|---|---|---|---|");
        for(int site = 1; site <= StrategyComparison.Sites; site++)
        {
            string title = string.Create(CultureInfo.InvariantCulture, $"site {site}, +{StrategyComparison.NightsAhead}");
            PrintNights(output, title, [MediumNight.Snapshot(site, StrategyComparison.NightsAhead)]);
        }
        List<PlanningSnapshot> nights = StrategyComparison.UnplannedNights().ToList();
        PrintNights(output, "all sites, all nights without a published plan", nights);
        output.WriteLine();
        PrintGaps(output, nights);
    }
}