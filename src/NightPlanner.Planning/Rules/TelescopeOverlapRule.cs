using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

/// <summary>Forbids a telescope to make two observations at the same time.</summary>
internal sealed class TelescopeOverlapRule : SeparationRule
{
    #region Base
    /// <inheritdoc />
    protected override string Description
    {
        get => "Overlap on the telescope";
    }

    /// <inheritdoc />
    public override string Code
    {
        get => "I6";
    }

    /// <inheritdoc />
    public override bool AppliesToTargetOfOpportunity
    {
        get => true;
    }

    /// <inheritdoc />
    protected override IReadOnlyList<PlannedAssignment> Neighbours(InstrumentSlot slot, PlanState plan)
    {
        return plan.OnTelescope(slot.TelescopeId);
    }

    /// <inheritdoc />
    protected override StartRange? ForbiddenStarts(
        PlanningBlock block,
        InstrumentSlot slot,
        int durationMinutes,
        PlannedAssignment other,
        NightConditions conditions
    )
    {
        return ClosestStarts(other, durationMinutes, gapMinutes: 0);
    }
    #endregion
}