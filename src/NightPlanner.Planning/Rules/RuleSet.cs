using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

internal sealed class RuleSet(IReadOnlyList<IPlanningRule> rules)
{
    #region Static
    public static RuleSet Standard { get; } = new(
        rules:
        [
            new InstalledInstrumentRule(),
            new SingleAssignmentRule(),
            new NotInPastRule(),
            new NightBoundsRule(),
            new VisibilityRule(),
            new StartConstraintRule(),
            new NightRangeRule(),
            new WeatherRule(),
            new MoonRule(),
            new MaintenanceWindowRule(),
            new DependencyRule(),
            new QuotaRule(),
            new TelescopeOverlapRule(),
            new ChangeOverRule(),
            new SlewRule(),
            new InstrumentOverlapRule(),
        ]
    );
    public static RuleSet ForAnyTarget { get; } = new(Standard.rules.Where(r => r is not VisibilityRule).ToList());
    public static RuleSet Coverage { get; } = new(
        Standard.rules.Where(r => r is InstalledInstrumentRule or NightBoundsRule or VisibilityRule).ToList()
    );

    private static bool Applies(IPlanningRule rule, PlanningBlock block)
    {
        return rule.AppliesToTargetOfOpportunity || !block.IsTargetOfOpportunity;
    }
    private static StartWindows Restrict(
        List<IPlanningRule> applied,
        PlanningBlock block,
        InstrumentSlot slot,
        PlanState plan,
        StartWindows starts
    )
    {
        foreach(IPlanningRule rule in applied.Where(r => Applies(r, block)))
        {
            if(starts.IsEmpty)
            {
                break;
            }
            starts = rule.Restrict(block, slot, plan, starts);
        }
        return starts;
    }
    #endregion

    #region Instance
    private readonly IReadOnlyList<IPlanningRule> rules = rules;
    private readonly List<IPlanningRule> fixedRules = rules.Where(r => !r.DependsOnPlan).ToList();
    private readonly List<IPlanningRule> planRules = rules.Where(r => r.DependsOnPlan).ToList();
    private readonly List<IPlanningRule> ownPlanRules = rules.Where(r => r.DependsOnPlan && r is not SeparationRule).ToList();
    private readonly List<SeparationRule> separationRules = rules.OfType<SeparationRule>().ToList();

    public IEnumerable<IPlanningRule> RulesFor(PlanningBlock block)
    {
        return this.rules.Where(r => Applies(r, block));
    }
    public StartWindows RestrictByConditions(PlanningBlock block, InstrumentSlot slot, PlanState plan)
    {
        return Restrict(this.fixedRules, block, slot, plan, StartWindows.Any);
    }
    public StartWindows RestrictByPlan(PlanningBlock block, InstrumentSlot slot, PlanState plan, StartWindows starts)
    {
        return Restrict(this.planRules, block, slot, plan, starts);
    }
    public StartWindows RestrictAlone(PlanningBlock block, InstrumentSlot slot, PlanState plan, StartWindows starts)
    {
        //Without the rules on the distance to other assignments: as if every conflicting assignment could be displaced.
        return Restrict(this.ownPlanRules, block, slot, plan, starts);
    }
    public IReadOnlyList<Separation> SeparationsOf(PlanningBlock block, InstrumentSlot slot, PlanState plan)
    {
        return this.separationRules.Where(r => Applies(r, block)).SelectMany(r => r.SeparationsOf(block, slot, plan)).ToList();
    }
    public int GapAfter(PlannedAssignment previous, PlannedAssignment next, NightConditions conditions)
    {
        //The rules run in parallel, so the longest gap is enough for all of them.
        IEnumerable<SeparationRule> applied = this.separationRules.Where(r => Applies(r, previous.Block) && Applies(r, next.Block));
        return applied.Max(r => r.GapAfter(previous, next, conditions));
    }
    public IReadOnlyList<RuleViolation> Check(PlanState plan)
    {
        return plan.Assignments.SelectMany(a => RulesFor(a.Block).SelectMany(r => r.Check(a, plan))).ToList();
    }
    #endregion
}