using NightPlanner.Domain.Targets;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

internal sealed class VisibilityRule : StartRule
{
    #region Base
    public override string Code
    {
        get => "I2";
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
        return $"Target {assignment.Block.TargetId} is not visible during the whole assignment.";
    }
    public override StartWindows Restrict(PlanningBlock block, InstrumentSlot slot, PlanState plan, StartWindows starts)
    {
        NightConditions conditions = plan.Conditions;
        return starts.Intersect(StartWindows.Of(conditions.VisibilityOf(block.TargetId).Select(StartsIn)));

        StartRange StartsIn(VisibilityWindow window)
        {
            return new StartRange(conditions.MinuteOf(window.Start), conditions.MinuteOf(window.End) - block.DurationMinutes);
        }
    }
    #endregion
}