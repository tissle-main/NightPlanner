using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

internal sealed class NightRangeRule : StartRule
{
    #region Base
    public override string Code
    {
        //The specification calls an instance of a series time-critical, so its nights are a part of rule I3.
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
        get => false;
    }

    protected override string Describe(PlannedAssignment assignment)
    {
        return "The night is outside the interval of this instance of the series.";
    }
    public override StartWindows Restrict(PlanningBlock block, InstrumentSlot slot, PlanState plan, StartWindows starts)
    {
        bool allowed = block.Nights is null || block.Nights.Contains(plan.Conditions.Snapshot.NightDate);
        return allowed ? starts : StartWindows.None;
    }
    #endregion
}