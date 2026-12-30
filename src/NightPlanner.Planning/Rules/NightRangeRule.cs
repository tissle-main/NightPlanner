using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

/// <summary>Allows an instance of a series only on its own nights.</summary>
internal sealed class NightRangeRule : StartRule
{
    #region Base
    /// <inheritdoc />
    public override string Code
    {
        //An instance of a series is time-critical, so its nights share the code with the rule about the allowed start.
        get => "I3";
    }

    /// <inheritdoc />
    public override string? UnscheduledReason
    {
        get => UnscheduledReasons.TimeConstraint;
    }

    /// <inheritdoc />
    public override bool DependsOnPlan
    {
        get => false;
    }

    /// <inheritdoc />
    public override bool AppliesToTargetOfOpportunity
    {
        get => false;
    }

    /// <inheritdoc />
    protected override string Describe(PlannedAssignment assignment)
    {
        return "The night is outside the interval of this instance of the series.";
    }

    /// <inheritdoc />
    public override StartWindows Restrict(PlanningBlock block, InstrumentSlot slot, PlanState plan, StartWindows starts)
    {
        bool allowed = block.Nights is null || block.Nights.Contains(plan.Conditions.Snapshot.NightDate);
        return allowed ? starts : StartWindows.None;
    }
    #endregion
}