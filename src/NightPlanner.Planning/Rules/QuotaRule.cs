using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

/// <summary>Requires the planned time of a program to fit into its remaining quota.</summary>
internal sealed class QuotaRule : StartRule
{
    #region Base
    /// <inheritdoc />
    public override string Code
    {
        get => "I9";
    }

    /// <inheritdoc />
    public override string? UnscheduledReason
    {
        get => UnscheduledReasons.QuotaExceeded;
    }

    /// <inheritdoc />
    public override bool DependsOnPlan
    {
        get => true;
    }

    /// <inheritdoc />
    public override bool AppliesToTargetOfOpportunity
    {
        get => false;
    }

    /// <inheritdoc />
    protected override string Describe(PlannedAssignment assignment)
    {
        return $"The plan exceeds the quota of program {assignment.Block.ProgramId}.";
    }

    /// <inheritdoc />
    public override StartWindows Restrict(PlanningBlock block, InstrumentSlot slot, PlanState plan, StartWindows starts)
    {
        int remaining = plan.Conditions.Program(block.ProgramId!.Value).RemainingMinutes;
        bool fits = plan.MinutesOfOthers(block) + block.DurationMinutes <= remaining;
        return fits ? starts : StartWindows.None;
    }
    #endregion
}