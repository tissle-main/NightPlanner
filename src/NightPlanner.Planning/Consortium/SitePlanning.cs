using NightPlanner.Planning.Ordering;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.Strategies;

namespace NightPlanner.Planning.Consortium;

internal sealed class SitePlanning
{
    private readonly PlacementSearch conditionsSearch;
    private PlanState plan;
    private OrderOptimization? optimization;

    public int SiteId { get; }
    public PlanningSnapshot Snapshot { get; }
    public IReadOnlyList<PlanningBlock> Placeable { get; }
    public IReadOnlyList<PlannedAssignment> Assignments
    {
        get => this.plan.Assignments;
    }

    public SitePlanning(SiteSnapshot site, CancellationToken cancellationToken)
    {
        SiteId = site.SiteId;
        Snapshot = site.Snapshot;
        this.plan = new PlanState(new NightConditions(site.Snapshot));
        this.conditionsSearch = new PlacementSearch(RuleSet.Standard, this.plan);

        //The most expensive part of planning. It depends neither on the plan nor on the quotas, so every later step uses the same result.
        Placeable = site.Snapshot.Blocks.Where(IsPlaceable).OrderBy(b => b.Id).ToList();

        bool IsPlaceable(PlanningBlock block)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return !block.IsTargetOfOpportunity && this.conditionsSearch.PossibleStarts(block).Count > 0;
        }
    }

    private void Restart(IEnumerable<PlanningBlock> blocks, IEnumerable<PlanningProgram> programs)
    {
        //The same assignments under other limits: the conditions of a plan do not change once it is created.
        PlanState restarted = new(new NightConditions(Snapshot with
        {
            Blocks = blocks.ToList(),
            Programs = programs.ToList(),
        }));
        foreach(PlannedAssignment assignment in this.plan.Assignments)
        {
            restarted.Add(assignment);
        }
        this.plan = restarted;
    }
    private void RestartBeside(IReadOnlyList<PlannedAssignment> elsewhere, IReadOnlyList<PlanningBlock> blocks)
    {
        //The site can use everything that the other sites have not taken.
        HashSet<int> taken = elsewhere.Select(a => a.Block.Id).ToHashSet();
        Dictionary<int, int> charged = elsewhere.GroupBy(a => a.Block.ProgramId!.Value).ToDictionary(
            keySelector: g => g.Key,
            elementSelector: g => g.Sum(a => a.Block.DurationMinutes)
        );
        Restart(blocks.Where(b => !taken.Contains(b.Id)), Snapshot.Programs.Select(Charge));

        PlanningProgram Charge(PlanningProgram program)
        {
            return program with
            {
                RemainingMinutes = program.RemainingMinutes - charged.GetValueOrDefault(program.Id),
            };
        }
    }
    public void Fill(SiteShare share, IPlanningStrategy strategy, bool optimizeOrder, CancellationToken cancellationToken)
    {
        Restart(share.Blocks, share.Programs);
        PlacementSearch search = this.conditionsSearch.For(this.plan);
        strategy.Fill(this.plan, search, cancellationToken);
        if(optimizeOrder)
        {
            this.optimization = new OrderOptimizer(RuleSet.Standard, this.plan, search).Run(cancellationToken);
        }
    }
    public void Refill(IReadOnlyList<PlannedAssignment> elsewhere, CancellationToken cancellationToken)
    {
        RestartBeside(elsewhere, Placeable);
        new GreedyFill(this.plan, this.conditionsSearch.For(this.plan)).Run(cancellationToken);
        if(this.optimization is not null)
        {
            this.optimization = this.optimization with
            {
                OverheadMinutesAfter = PlanOverhead.MinutesOf(this.plan, RuleSet.Standard),
                PlanValueAfter = this.plan.Conditions.PlanValueOf(this.plan.Assignments),
            };
        }
    }
    public SiteDraft Finish(IReadOnlyList<PlannedAssignment> elsewhere, CancellationToken cancellationToken)
    {
        RestartBeside(elsewhere, Snapshot.Blocks);
        return new SiteDraft(SiteId, NightPlanBuilder.Describe(this.plan, this.optimization, cancellationToken));
    }
}