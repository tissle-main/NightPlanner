using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

/// <summary>Requires a time-critical block to start within its window.</summary>
internal sealed class StartConstraintRule : StartRule
{
    #region Base
    /// <inheritdoc />
    public override string Code
    {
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
        //The execution window is kept as a start constraint.
        get => true;
    }

    /// <inheritdoc />
    protected override string Describe(PlannedAssignment assignment)
    {
        return "The assignment starts outside the allowed start window of the block.";
    }

    /// <inheritdoc />
    public override StartWindows Restrict(PlanningBlock block, InstrumentSlot slot, PlanState plan, StartWindows starts)
    {
        if(block.EarliestStart is not DateTimeOffset earliest)
        {
            return starts;
        }
        if(block.LatestStart is not DateTimeOffset latest)
        {
            return starts;
        }
        return starts.Within(plan.Conditions.MinuteOf(earliest), plan.Conditions.MinuteOf(latest));
    }
    #endregion
}