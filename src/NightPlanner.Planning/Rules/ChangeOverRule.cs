using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

internal sealed class ChangeOverRule : SeparationRule
{
    #region Base
    protected override string Description
    {
        get => "Not enough time to change the instrument";
    }
    public override string Code
    {
        get => "I7";
    }
    public override bool AppliesToTargetOfOpportunity
    {
        get => false;
    }

    protected override IReadOnlyList<PlannedAssignment> Neighbours(InstrumentSlot slot, PlanState plan)
    {
        //Checking every assignment is the same as checking adjacent ones: a farther one with another instrument is separated
        //by at least the change-over that happens somewhere between them. Targets of opportunity are the exception, see the base class.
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
        if(other.Slot.InstrumentId == slot.InstrumentId)
        {
            return null;
        }
        return ClosestStarts(other, durationMinutes, conditions.ChangeOverMinutesOf(slot.TelescopeId));
    }
    #endregion
}