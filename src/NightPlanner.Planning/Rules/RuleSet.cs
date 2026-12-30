using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

/// <summary>Set of rules applied together.</summary>
/// <param name="rules">Rules of planning.</param>
internal sealed class RuleSet(IReadOnlyList<IPlanningRule> rules)
{
    #region Static
    /// <summary>All the rules of a valid plan.</summary>
    /// <remarks>The order matters: the first rule that leaves no possible start gives the reason for an unplanned block.</remarks>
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

    /// <summary>Standard rules without visibility, for a search that is not tied to a target.</summary>
    public static RuleSet ForAnyTarget { get; } = new(Standard.rules.Where(r => r is not VisibilityRule).ToList());

    /// <summary>Only the rules about the instrument, the night and visibility, for estimates that ignore everything that can still change.</summary>
    public static RuleSet Coverage { get; } = new(
        Standard.rules.Where(r => r is InstalledInstrumentRule or NightBoundsRule or VisibilityRule).ToList()
    );

    /// <summary>Tells whether the rule applies to the block.</summary>
    /// <param name="rule">Rule to check.</param>
    /// <param name="block">Observation block.</param>
    /// <returns><c>true</c> if the rule applies to the block; otherwise, <c>false</c>.</returns>
    private static bool Applies(IPlanningRule rule, PlanningBlock block)
    {
        return rule.AppliesToTargetOfOpportunity || !block.IsTargetOfOpportunity;
    }

    /// <summary>Applies the rules one by one until no start is left.</summary>
    /// <param name="applied">List to which every applied rule is added.</param>
    /// <param name="block">Observation block.</param>
    /// <param name="slot">Telescope with the instrument for the observation.</param>
    /// <param name="plan">Plan of the night.</param>
    /// <param name="starts">Starts that are still possible.</param>
    /// <returns>The starts allowed by all the rules.</returns>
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
    /// <summary>All the rules of the set in the order of application.</summary>
    private readonly IReadOnlyList<IPlanningRule> rules = rules;

    /// <summary>Rules that depend only on the conditions of the night.</summary>
    private readonly List<IPlanningRule> fixedRules = rules.Where(r => !r.DependsOnPlan).ToList();

    /// <summary>Rules that depend on the other assignments.</summary>
    private readonly List<IPlanningRule> planRules = rules.Where(r => r.DependsOnPlan).ToList();

    /// <summary>Rules that depend on the plan but not on the distance to other assignments.</summary>
    private readonly List<IPlanningRule> ownPlanRules = rules.Where(r => r.DependsOnPlan && r is not SeparationRule).ToList();

    /// <summary>Rules about the distance to other assignments.</summary>
    private readonly List<SeparationRule> separationRules = rules.OfType<SeparationRule>().ToList();

    /// <summary>Returns the rules that apply to the block.</summary>
    /// <param name="block">Observation block.</param>
    /// <returns>The rules that apply to the block.</returns>
    public IEnumerable<IPlanningRule> RulesFor(PlanningBlock block)
    {
        return this.rules.Where(r => Applies(r, block));
    }

    /// <summary>Returns the starts that the conditions of the night allow.</summary>
    /// <param name="block">Observation block.</param>
    /// <param name="slot">Telescope with the instrument for the observation.</param>
    /// <param name="plan">Plan of the night.</param>
    /// <returns>The starts that the conditions of the night allow.</returns>
    public StartWindows RestrictByConditions(PlanningBlock block, InstrumentSlot slot, PlanState plan)
    {
        return Restrict(this.fixedRules, block, slot, plan, StartWindows.Any);
    }

    /// <summary>Returns those of the given starts that the other assignments allow.</summary>
    /// <param name="block">Observation block.</param>
    /// <param name="slot">Telescope with the instrument for the observation.</param>
    /// <param name="plan">Plan of the night.</param>
    /// <param name="starts">Starts that are still possible.</param>
    /// <returns>Those of the given starts that the other assignments allow.</returns>
    public StartWindows RestrictByPlan(PlanningBlock block, InstrumentSlot slot, PlanState plan, StartWindows starts)
    {
        return Restrict(this.planRules, block, slot, plan, starts);
    }

    /// <summary>Returns those of the given starts that are allowed when the distance to other assignments is ignored.</summary>
    /// <param name="block">Observation block.</param>
    /// <param name="slot">Telescope with the instrument for the observation.</param>
    /// <param name="plan">Plan of the night.</param>
    /// <param name="starts">Starts that are still possible.</param>
    /// <returns>Those of the given starts that are allowed when the distance to other assignments is ignored.</returns>
    public StartWindows RestrictAlone(PlanningBlock block, InstrumentSlot slot, PlanState plan, StartWindows starts)
    {
        //Without the rules on the distance to other assignments: as if every conflicting assignment could be displaced.
        return Restrict(this.ownPlanRules, block, slot, plan, starts);
    }

    /// <summary>Returns the starts that each of the other assignments makes impossible for the block.</summary>
    /// <param name="block">Observation block.</param>
    /// <param name="slot">Telescope with the instrument for the observation.</param>
    /// <param name="plan">Plan of the night.</param>
    /// <returns>The starts that each of the other assignments makes impossible for the block.</returns>
    public IReadOnlyList<Separation> SeparationsOf(PlanningBlock block, InstrumentSlot slot, PlanState plan)
    {
        return this.separationRules.Where(r => Applies(r, block)).SelectMany(r => r.SeparationsOf(block, slot, plan)).ToList();
    }

    /// <summary>Returns the time required between two adjacent assignments of a telescope, in minutes.</summary>
    /// <param name="previous">Earlier of the two assignments.</param>
    /// <param name="next">Later of the two assignments.</param>
    /// <param name="conditions">Conditions of the night.</param>
    /// <returns>The time required between two adjacent assignments of a telescope, in minutes.</returns>
    public int GapAfter(PlannedAssignment previous, PlannedAssignment next, NightConditions conditions)
    {
        //The rules run in parallel, so the longest gap is enough for all of them.
        IEnumerable<SeparationRule> applied = this.separationRules.Where(r => Applies(r, previous.Block) && Applies(r, next.Block));
        return applied.Max(r => r.GapAfter(previous, next, conditions));
    }

    /// <summary>Returns every violation of the rules in the plan.</summary>
    /// <param name="plan">Plan of the night.</param>
    /// <returns>Every violation of the rules in the plan.</returns>
    public IReadOnlyList<RuleViolation> Check(PlanState plan)
    {
        return plan.Assignments.SelectMany(a => RulesFor(a.Block).SelectMany(r => r.Check(a, plan))).ToList();
    }
    #endregion
}