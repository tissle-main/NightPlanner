using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

internal interface IPlanningRule
{
    public abstract string Code { get; }
    public abstract string? UnscheduledReason { get; }
    public abstract bool DependsOnPlan { get; }
    public abstract bool AppliesToTargetOfOpportunity { get; }

    public abstract StartWindows Restrict(PlanningBlock block, InstrumentSlot slot, PlanState plan, StartWindows starts);
    public abstract IEnumerable<RuleViolation> Check(PlannedAssignment assignment, PlanState plan);
}