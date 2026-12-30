using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

/// <summary>Condition that every assignment of a plan has to meet.</summary>
/// <remarks>The same implementation is used to search for possible starts and to check finished plans.</remarks>
internal interface IPlanningRule
{
    /// <summary>Code of the rule that is reported with a violation.</summary>
    public abstract string Code { get; }

    /// <summary>Reason reported for a block that this rule keeps out of the plan; null when such a block is not listed.</summary>
    public abstract string? UnscheduledReason { get; }

    /// <summary>Whether the result depends on the other assignments and not only on the conditions of the night.</summary>
    public abstract bool DependsOnPlan { get; }

    /// <summary>Whether the rule applies to targets of opportunity.</summary>
    public abstract bool AppliesToTargetOfOpportunity { get; }

    /// <summary>Returns those of the given starts that the rule allows for the block on the slot.</summary>
    /// <param name="block">Observation block.</param>
    /// <param name="slot">Telescope with the instrument for the observation.</param>
    /// <param name="plan">Plan of the night.</param>
    /// <param name="starts">Starts that are still possible.</param>
    /// <returns>Those of the given starts that the rule allows for the block on the slot.</returns>
    public abstract StartWindows Restrict(PlanningBlock block, InstrumentSlot slot, PlanState plan, StartWindows starts);

    /// <summary>Returns the violations of the rule by an assignment of the plan.</summary>
    /// <param name="assignment">Assignment to check.</param>
    /// <param name="plan">Plan of the night.</param>
    /// <returns>The violations of the rule by an assignment of the plan.</returns>
    public abstract IEnumerable<RuleViolation> Check(PlannedAssignment assignment, PlanState plan);
}