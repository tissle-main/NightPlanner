using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

internal sealed class TelescopeOverlapRule : SeparationRule
{
    #region Base
    protected override string Description
    {
        get => "Overlap on the telescope";
    }
    public override string Code
    {
        get => "I6";
    }
    public override bool AppliesToTargetOfOpportunity
    {
        get => true;
    }

    protected override IReadOnlyList<PlannedAssignment> Neighbours(InstrumentSlot slot, PlanState plan)
    {
        return plan.OnTelescope(slot.TelescopeId);
    }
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