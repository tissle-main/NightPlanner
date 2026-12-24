using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

internal sealed class SlewRule : SeparationRule
{
    #region Base
    protected override string Description
    {
        get => "Not enough time to point the telescope at the next target";
    }
    public override string Code
    {
        get => "I12";
    }
    public override bool AppliesToTargetOfOpportunity
    {
        get => false;
    }

    protected override IReadOnlyList<PlannedAssignment> Neighbours(InstrumentSlot slot, PlanState plan)
    {
        //As with the change-over, checking every assignment is the same as checking adjacent ones: a detour through the targets
        //between them is never shorter than the direct way.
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
        if(other.Block.TargetId == block.TargetId)
        {
            return null;
        }
        return ClosestStarts(other, durationMinutes, conditions.SlewMinutesOf(slot.TelescopeId, other.Block.TargetId, block.TargetId));
    }
    #endregion
}