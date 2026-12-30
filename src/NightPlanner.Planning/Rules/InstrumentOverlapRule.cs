using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

/// <summary>Forbids an instrument to make two observations at the same time.</summary>
internal sealed class InstrumentOverlapRule : SeparationRule
{
    #region Base
    /// <inheritdoc />
    protected override string Description
    {
        get => "The instrument is used on two telescopes at once";
    }

    /// <inheritdoc />
    public override string Code
    {
        get => "I11";
    }

    /// <inheritdoc />
    public override bool AppliesToTargetOfOpportunity
    {
        get => true;
    }

    /// <inheritdoc />
    protected override IReadOnlyList<PlannedAssignment> Neighbours(InstrumentSlot slot, PlanState plan)
    {
        return plan.WithInstrument(slot.InstrumentId);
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
        return other.Slot.TelescopeId == slot.TelescopeId ? null : ClosestStarts(other, durationMinutes, gapMinutes: 0);
    }
    #endregion
}