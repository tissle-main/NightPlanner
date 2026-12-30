using NightPlanner.Domain.Targets;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

/// <summary>Requires the target to be visible during the whole observation.</summary>
internal sealed class VisibilityRule : StartRule
{
    #region Base
    /// <inheritdoc />
    public override string Code
    {
        get => "I2";
    }

    /// <inheritdoc />
    public override string? UnscheduledReason
    {
        get => UnscheduledReasons.NotVisible;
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
        return $"Target {assignment.Block.TargetId} is not visible during the whole assignment.";
    }

    /// <inheritdoc />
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