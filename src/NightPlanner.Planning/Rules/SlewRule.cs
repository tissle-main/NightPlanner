using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

/// <summary>Requires enough time to turn the telescope between observations of different targets.</summary>
internal sealed class SlewRule : SeparationRule
{
    #region Base
    /// <inheritdoc />
    protected override string Description
    {
        get => "Not enough time to point the telescope at the next target";
    }

    /// <inheritdoc />
    public override string Code
    {
        get => "I12";
    }

    /// <inheritdoc />
    public override bool AppliesToTargetOfOpportunity
    {
        get => false;
    }

    /// <inheritdoc />
    protected override IReadOnlyList<PlannedAssignment> Neighbours(InstrumentSlot slot, PlanState plan)
    {
        //As with the change-over, checking every assignment is the same as checking adjacent ones: a detour through the targets
        //between them is never shorter than the direct way.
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
        if(other.Block.TargetId == block.TargetId)
        {
            return null;
        }
        return ClosestStarts(other, durationMinutes, conditions.SlewMinutesOf(slot.TelescopeId, other.Block.TargetId, block.TargetId));
    }
    #endregion
}