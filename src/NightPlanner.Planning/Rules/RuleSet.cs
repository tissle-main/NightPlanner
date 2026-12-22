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
            new WeatherRule(),
            new DependencyRule(),
            new QuotaRule(),
            new TelescopeOverlapRule(),
            new ChangeOverRule(),
            new InstrumentOverlapRule(),
        ]
    );

    private static StartWindows Restrict(
        List<IPlanningRule> applied,
        PlanningBlock block,
        InstrumentSlot slot,
        PlanState plan,
        StartWindows starts
    )
    {
        foreach(IPlanningRule rule in applied)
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
    private readonly List<IPlanningRule> fixedRules = rules.Where(r => !r.DependsOnPlan).ToList();
    private readonly List<IPlanningRule> planRules = rules.Where(r => r.DependsOnPlan).ToList();
    private readonly List<IPlanningRule> ownPlanRules = rules.Where(r => r.DependsOnPlan && r is not SeparationRule).ToList();
    private readonly List<SeparationRule> separationRules = rules.OfType<SeparationRule>().ToList();

    public IReadOnlyList<IPlanningRule> Rules { get; } = rules;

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
        return this.separationRules.SelectMany(r => r.SeparationsOf(block, slot, plan)).ToList();
    }
    public IReadOnlyList<RuleViolation> Check(PlanState plan)
    {
        return plan.Assignments.SelectMany(a => Rules.SelectMany(r => r.Check(a, plan))).ToList();
    }
    #endregion
}