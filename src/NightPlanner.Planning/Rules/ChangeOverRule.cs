using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

/// <summary>Requires enough time to change the instrument between adjacent observations of a telescope.</summary>
internal sealed class ChangeOverRule : SeparationRule
{
    #region Base
    /// <inheritdoc />
    protected override string Description
    {
        get => "Not enough time to change the instrument";
    }

    /// <inheritdoc />
    public override string Code
    {
        get => "I7";
    }

    /// <inheritdoc />
    public override bool AppliesToTargetOfOpportunity
    {
        get => false;
    }

    /// <inheritdoc />
    protected override IReadOnlyList<PlannedAssignment> Neighbours(InstrumentSlot slot, PlanState plan)
    {
        //Checking every assignment is the same as checking adjacent ones: a farther one with another instrument is separated
        //by at least the change-over that happens somewhere between them. Targets of opportunity are the exception, see the base class.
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
        if(other.Slot.InstrumentId == slot.InstrumentId)
        {
            return null;
        }
        return ClosestStarts(other, durationMinutes, conditions.ChangeOverMinutesOf(slot.TelescopeId));
    }
    #endregion
}