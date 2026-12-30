using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

/// <summary>Forbids observations while the telescope is under maintenance.</summary>
internal sealed class MaintenanceWindowRule : StartRule
{
    #region Base
    /// <inheritdoc />
    public override string Code
    {
        get => RuleCodes.Maintenance;
    }

    /// <inheritdoc />
    public override string? UnscheduledReason
    {
        get => UnscheduledReasons.Maintenance;
    }

    /// <inheritdoc />
    public override bool DependsOnPlan
    {
        get => false;
    }

    /// <inheritdoc />
    public override bool AppliesToTargetOfOpportunity
    {
        get => true;
    }

    /// <inheritdoc />
    protected override string Describe(PlannedAssignment assignment)
    {
        return $"Telescope {assignment.Slot.TelescopeId} is under maintenance during the assignment.";
    }

    /// <inheritdoc />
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