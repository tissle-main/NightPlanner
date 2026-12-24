using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

internal sealed class InstrumentOverlapRule : SeparationRule
{
    #region Base
    protected override string Description
    {
        get => "The instrument is used on two telescopes at once";
    }
    public override string Code
    {
        get => "I11";
    }
    public override bool AppliesToTargetOfOpportunity
    {
        get => true;
    }

    protected override IReadOnlyList<PlannedAssignment> Neighbours(InstrumentSlot slot, PlanState plan)
    {
        return plan.WithInstrument(slot.InstrumentId);
    }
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