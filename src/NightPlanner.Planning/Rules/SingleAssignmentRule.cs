using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

internal sealed class SingleAssignmentRule : StartRule
{
    #region Base
    public override string Code
    {
        get => "I10";
    }
    public override string? UnscheduledReason
    {
        get => null;
    }
    public override bool DependsOnPlan
    {
        get => false;
    }
    public override bool AppliesToTargetOfOpportunity
    {
        get => false;
    }

    protected override string Describe(PlannedAssignment assignment)
    {
        return $"The observation block is {assignment.Block.Status}, only a pending block can be assigned.";
    }
    public override StartWindows Restrict(PlanningBlock block, InstrumentSlot slot, PlanState plan, StartWindows starts)
    {
        //A plan holds a block at most once, so another assignment can only come from another plan, which makes the block not pending.
        return block.Status == ObservationBlockStatus.Pending ? starts : StartWindows.None;
    }
    #endregion
}