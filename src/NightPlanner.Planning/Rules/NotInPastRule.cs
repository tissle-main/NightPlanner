using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

internal sealed class NotInPastRule : StartRule
{
    #region Base
    public override string Code
    {
        get => "NOT_IN_PAST";
    }
    public override string? UnscheduledReason
    {
        get => UnscheduledReasons.NotVisible;
    }
    public override bool DependsOnPlan
    {
        get => false;
    }
    public override bool AppliesToTargetOfOpportunity
    {
        get => true;
    }

    protected override string Describe(PlannedAssignment assignment)
    {
        return "The assignment starts in the past.";
    }
    public override StartWindows Restrict(PlanningBlock block, InstrumentSlot slot, PlanState plan, StartWindows starts)
    {
        return starts.Within(plan.Conditions.MinuteOf(plan.Conditions.Snapshot.Now), int.MaxValue);
    }
    #endregion
}