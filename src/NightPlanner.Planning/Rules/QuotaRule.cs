using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

internal sealed class QuotaRule : StartRule
{
    #region Base
    public override string Code
    {
        get => "I9";
    }
    public override string? UnscheduledReason
    {
        get => UnscheduledReasons.QuotaExceeded;
    }
    public override bool DependsOnPlan
    {
        get => true;
    }
    public override bool AppliesToTargetOfOpportunity
    {
        get => false;
    }

    protected override string Describe(PlannedAssignment assignment)
    {
        return $"The plan exceeds the quota of program {assignment.Block.ProgramId}.";
    }
    public override StartWindows Restrict(PlanningBlock block, InstrumentSlot slot, PlanState plan, StartWindows starts)
    {
        int remaining = plan.Conditions.Program(block.ProgramId!.Value).RemainingMinutes;
        bool fits = plan.MinutesOfOthers(block) + block.DurationMinutes <= remaining;
        return fits ? starts : StartWindows.None;
    }
    #endregion
}