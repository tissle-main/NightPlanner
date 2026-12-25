using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

internal sealed class MaintenanceWindowRule : StartRule
{
    #region Base
    public override string Code
    {
        get => RuleCodes.Maintenance;
    }
    public override string? UnscheduledReason
    {
        get => UnscheduledReasons.Maintenance;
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
        return $"Telescope {assignment.Slot.TelescopeId} is under maintenance during the assignment.";
    }
    public override StartWindows Restrict(PlanningBlock block, InstrumentSlot slot, PlanState plan, StartWindows starts)
    {
        NightConditions conditions = plan.Conditions;
        IEnumerable<StartRange> blocked = conditions.MaintenanceOf(slot.TelescopeId).Select(
            w => BlockedStarts.Of(conditions.MinuteOf(w.Start), conditions.MinuteOf(w.End), block.DurationMinutes)
        );
        return starts.Except(StartWindows.Of(blocked));
    }
    #endregion
}