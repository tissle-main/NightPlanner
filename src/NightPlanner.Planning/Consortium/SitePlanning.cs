using NightPlanner.Planning.Ordering;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.Strategies;

namespace NightPlanner.Planning.Consortium;

/// <summary>Planning of one site within a common night.</summary>
internal sealed class SitePlanning
{
    /// <summary>Search that keeps the starts allowed by the conditions of the night, which are the same at every step.</summary>
    private readonly PlacementSearch conditionsSearch;

    /// <summary>Current state of the plan.</summary>
    private PlanState plan;

    /// <summary>Result of the order optimization; null when it was not requested.</summary>
    private OrderOptimization? optimization;

    /// <summary>Planned site.</summary>
    public int SiteId { get; }

    /// <summary>Data the site is planned from.</summary>
    public PlanningSnapshot Snapshot { get; }

    /// <summary>Blocks that the conditions of the night allow at this site, ordered by identifier.</summary>
    public IReadOnlyList<PlanningBlock> Placeable { get; }

    /// <summary>Current assignments of the site.</summary>
    public IReadOnlyList<PlannedAssignment> Assignments
    {
        get => this.plan.Assignments;
    }

    /// <summary>Prepares the planning of a site and finds the blocks that can be observed there.</summary>
    /// <param name="site">Site with its planning data.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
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

    /// <summary>Replaces the blocks and quotas of the plan and keeps its assignments.</summary>
    /// <param name="blocks">Blocks that the site may use.</param>
    /// <param name="programs">Programs with the quotas that the site may use.</param>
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

    /// <summary>Restarts the plan with everything that the other sites have not taken.</summary>
    /// <param name="elsewhere">Assignments of the other sites.</param>
    /// <param name="blocks">Blocks that the site may use.</param>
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

    /// <summary>Fills an empty plan within the share of the site.</summary>
    /// <param name="share">Blocks and quotas that the site may use.</param>
    /// <param name="strategy">Strategy that fills the plan.</param>
    /// <param name="optimizeOrder">Whether to reduce the overhead by changing the order of observations.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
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

    /// <summary>Adds blocks that still fit after the other sites were planned.</summary>
    /// <param name="elsewhere">Assignments of the other sites.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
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

    /// <summary>Returns the draft with the reasons why the remaining blocks are not in it.</summary>
    /// <param name="elsewhere">Assignments of the other sites.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The draft with the reasons why the remaining blocks are not in it.</returns>
    public SiteDraft Finish(IReadOnlyList<PlannedAssignment> elsewhere, CancellationToken cancellationToken)
    {
        RestartBeside(elsewhere, Snapshot.Blocks);
        return new SiteDraft(SiteId, NightPlanBuilder.Describe(this.plan, this.optimization, cancellationToken));
    }
}