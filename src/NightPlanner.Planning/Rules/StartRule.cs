using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

internal abstract class StartRule : IPlanningRule
{
    #region Instance
    protected abstract string Describe(PlannedAssignment assignment);
    #endregion

    #region IPlanningRule
    public abstract string Code { get; }
    public abstract string? UnscheduledReason { get; }
    public abstract bool DependsOnPlan { get; }
    public abstract bool AppliesToTargetOfOpportunity { get; }

    public abstract StartWindows Restrict(PlanningBlock block, InstrumentSlot slot, PlanState plan, StartWindows starts);
    public virtual IEnumerable<RuleViolation> Check(PlannedAssignment assignment, PlanState plan)
    {
        //The same condition as in the search: the start of the assignment has to survive the restriction.
        StartWindows start = StartWindows.Of([new StartRange(assignment.Start, assignment.Start)]);
        if(Restrict(assignment.Block, assignment.Slot, plan, start).IsEmpty)
        {
            yield return new RuleViolation(Code, assignment.Block.Id, ConflictsWith: null, Describe(assignment));
        }
    }
    #endregion
}