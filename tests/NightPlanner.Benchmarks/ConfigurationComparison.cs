using System.Globalization;
using NightPlanner.Planning.Configuration;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.Tests.Fakes;

namespace NightPlanner.Benchmarks;

internal static class ConfigurationComparison
{
    private const int FirstNight = 30;
    private const int LastNight = 78;
    private const int RandomCases = 10_000;
    private const int RandomTelescopes = 8;
    private const int RandomInstruments = 12;

    private static void Print(TextWriter output, string title, List<(long Greedy, long Exact)> results)
    {
        List<double> gaps = results.Where(r => r.Exact > 0).Select(r => 100d * (r.Exact - r.Greedy) / r.Exact).ToList();
        int optimal = results.Count(r => r.Greedy == r.Exact);
        string gap = string.Create(CultureInfo.InvariantCulture, $"{gaps.Average():F2} | {gaps.Max():F2}");
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"| {title} | {results.Count} | {optimal} | {gap} |"));
    }
    private static (long Greedy, long Exact) Compare(IReadOnlyList<TelescopePorts> telescopes, IReadOnlyList<ConfigurationPair> pairs)
    {
        long greedy = GreedyConfiguration.Choose(telescopes, pairs).Sum(p => p.ScoreMinutes);
        return (greedy, ExactConfiguration.Choose(telescopes, pairs).Sum(p => p.ScoreMinutes));
    }
    public static List<ConfigurationPair> DemandOf(IReadOnlyList<PlanningSnapshot> sites)
    {
        return sites.SelectMany(s => ConfigurationDemand.Of(s, CancellationToken.None)).ToList();
    }
    public static (List<TelescopePorts> Telescopes, List<ConfigurationPair> Pairs) CreateRandom(Random random, int telescopes, int instruments)
    {
        //Every instrument fits on about 40 % of the telescopes, and the demand depends on the telescope.
        List<TelescopePorts> ports = Enumerable.Range(1, telescopes).Select(t => new TelescopePorts(t, random.Next(1, 4))).ToList();
        IEnumerable<ConfigurationPair> all = Enumerable.Range(1, instruments).SelectMany(
            i => ports.Select(t => new ConfigurationPair(t.TelescopeId, i, random.Next(1, 100_000)))
        );
        return (ports, all.Where(_ => random.Next(100) < 40).ToList());
    }
    public static void Print(TextWriter output)
    {
        output.WriteLine("| Data | Cases | Greedy is optimal | Mean gap, % | Max gap, % |");
        output.WriteLine("|---|---|---|---|---|");
        List<(IReadOnlyList<TelescopePorts> Telescopes, IReadOnlyList<PlanningSnapshot> Sites)> nights = Enumerable.Range(
            start: FirstNight,
            count: LastNight - FirstNight + 1
        ).Select(MediumNight.PossibleConfigurations).ToList();
        Print(output, "medium, all sites", nights.Select(n => Compare(n.Telescopes, DemandOf(n.Sites))).ToList());

        Random random = new(1);
        Print(output, "random, 8 telescopes, 12 instruments", Enumerable.Range(0, RandomCases).Select(_ =>
        {
            (List<TelescopePorts> telescopes, List<ConfigurationPair> pairs) = CreateRandom(random, RandomTelescopes, RandomInstruments);
            return Compare(telescopes, pairs);
        }).ToList());
    }
}