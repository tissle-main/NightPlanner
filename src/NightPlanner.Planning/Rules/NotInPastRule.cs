using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

/// <summary>Forbids observations that start in the past.</summary>
internal sealed class NotInPastRule : StartRule
{
    #region Base
    /// <inheritdoc />
    public override string Code
    {
        get => "NOT_IN_PAST";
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
        return "The assignment starts in the past.";
    }

    /// <inheritdoc />
    public override StartWindows Restrict(PlanningBlock block, InstrumentSlot slot, PlanState plan, StartWindows starts)
    {
        return starts.Within(plan.Conditions.MinuteOf(plan.Conditions.Snapshot.Now), int.MaxValue);
    }
    #endregion
}