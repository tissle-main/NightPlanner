using System.Globalization;
using NightPlanner.Planning;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.Strategies;
using NightPlanner.Planning.Tests.Fakes;

namespace NightPlanner.Benchmarks;

internal static class StrategyComparison
{
    public const int Sites = 3;
    private const int FirstNight = 30;
    private const int LastNight = 78;
    public const int NightsAhead = 40;

    private static void PrintNights(TextWriter output, string title, IReadOnlyList<int> sites, IReadOnlyList<int> nights)
    {
        foreach(string strategy in PlanningStrategies.Names)
        {
            List<NightPlanDraft> drafts = sites.SelectMany(s => nights.Select(n => MediumNight.Snapshot(s, n))).Select(
                s => NightPlanBuilder.Build(s, strategy, optimizeOrder: false, CancellationToken.None)
            ).ToList();
            decimal value = drafts.Sum(d => d.PlanValue);
            int assigned = drafts.Sum(d => d.Assignments.Count);
            int unscheduled = drafts.Sum(d => d.Unscheduled.Count);
            output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"| {title} | {strategy} | {value:F1} | {assigned} | {unscheduled} |"));
        }
    }
    public static IEnumerable<PlanningSnapshot> UnplannedNights()
    {
        IEnumerable<int> nights = Enumerable.Range(FirstNight, LastNight - FirstNight + 1);
        return nights.SelectMany(n => Enumerable.Range(1, Sites).Select(s => MediumNight.Snapshot(s, n)));
    }
    public static void Print(TextWriter output)
    {
        output.WriteLine("| Nights | Strategy | PlanValue | Assigned | Unscheduled |");
        output.WriteLine("|---|---|---|---|---|");
        for(int site = 1; site <= Sites; site++)
        {
            PrintNights(output, string.Create(CultureInfo.InvariantCulture, $"site {site}, +{NightsAhead}"), [site], [NightsAhead]);
        }
        List<int> later = Enumerable.Range(FirstNight, LastNight - FirstNight + 1).ToList();
        PrintNights(output, "all sites, all nights without a published plan", Enumerable.Range(1, Sites).ToList(), later);
    }
}