using System.Globalization;
using NightPlanner.Planning;
using NightPlanner.Planning.Consortium;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.Strategies;
using NightPlanner.Planning.Tests.Fakes;

namespace NightPlanner.Benchmarks;

internal static class ConsortiumComparison
{
    private const int FirstNight = 30;
    private const int LastNight = 78;

    private static List<NightPlanDraft> BuildOneByOne(IReadOnlyList<SiteSnapshot> sites, string strategy)
    {
        //The simplest correct way: every site gets what the sites before it have left.
        Dictionary<int, PlanningBlock> blocks = sites[0].Snapshot.Blocks.ToDictionary(b => b.Id);
        HashSet<int> taken = [];
        List<NightPlanDraft> drafts = [];
        foreach(SiteSnapshot site in sites)
        {
            ILookup<int?, int> charged = taken.Select(id => blocks[id]).ToLookup(b => b.ProgramId, b => b.DurationMinutes);
            PlanningSnapshot rest = site.Snapshot with
            {
                Blocks = site.Snapshot.Blocks.Where(b => !taken.Contains(b.Id)).ToList(),
                Programs = site.Snapshot.Programs.Select(Charge).ToList(),
            };
            NightPlanDraft draft = NightPlanBuilder.Build(rest, strategy, optimizeOrder: false, CancellationToken.None);
            taken.UnionWith(draft.Assignments.Select(a => a.BlockId));
            drafts.Add(draft);

            PlanningProgram Charge(PlanningProgram program)
            {
                return program with
                {
                    RemainingMinutes = program.RemainingMinutes - charged[program.Id].Sum(),
                };
            }
        }
        return drafts;
    }
    public static async Task PrintAsync(TextWriter output)
    {
        await output.WriteLineAsync("| Strategy | Way | PlanValue | Assigned |");
        await output.WriteLineAsync("|---|---|---|---|");
        List<IReadOnlyList<SiteSnapshot>> nights = Enumerable.Range(FirstNight, LastNight - FirstNight + 1).Select(MediumNight.Consortium).ToList();
        foreach(string strategy in PlanningStrategies.Names)
        {
            await PrintRowAsync(strategy, "one by one", nights.SelectMany(n => BuildOneByOne(n, strategy)).ToList());
            List<NightPlanDraft> shared = [];
            foreach(IReadOnlyList<SiteSnapshot> night in nights)
            {
                IReadOnlyList<SiteDraft> drafts = await ConsortiumPlanner.BuildAsync(
                    snapshots: night,
                    strategyName: strategy,
                    optimizeOrder: false,
                    degreeOfParallelism: night.Count,
                    cancellationToken: CancellationToken.None
                );
                shared.AddRange(drafts.Select(d => d.Draft));
            }
            await PrintRowAsync(strategy, "shares", shared);
        }

        async Task PrintRowAsync(string strategy, string way, List<NightPlanDraft> drafts)
        {
            int assigned = drafts.Sum(d => d.Assignments.Count);
            string values = string.Create(CultureInfo.InvariantCulture, $"{drafts.Sum(d => d.PlanValue):F1} | {assigned}");
            await output.WriteLineAsync($"| {strategy} | {way} | {values} |");
        }
    }
}