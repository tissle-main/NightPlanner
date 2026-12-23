using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

internal sealed class StartConstraintRule : StartRule
{
    #region Base
    public override string Code
    {
        get => "I3";
    }
    public override string? UnscheduledReason
    {
        get => UnscheduledReasons.TimeConstraint;
    }
    public override bool DependsOnPlan
    {
        get => false;
    }
    public override bool AppliesToTargetOfOpportunity
    {
        //The execution window is kept as a start constraint.
        get => true;
    }

    protected override string Describe(PlannedAssignment assignment)
    {
        return "The assignment starts outside the allowed start window of the block.";
    }
    public override StartWindows Restrict(PlanningBlock block, InstrumentSlot slot, PlanState plan, StartWindows starts)
    {
        if(block.EarliestStart is not DateTimeOffset earliest)
        {
            return starts;
        }
        if(block.LatestStart is not DateTimeOffset latest)
        {
            return starts;
        }
        return starts.Within(plan.Conditions.MinuteOf(earliest), plan.Conditions.MinuteOf(latest));
    }
    #endregion
}