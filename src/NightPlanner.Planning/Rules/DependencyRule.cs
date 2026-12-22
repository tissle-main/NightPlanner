using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

internal sealed class DependencyRule : StartRule
{
    #region Static
    private static int AddLag(int minute, int lagMinutes)
    {
        //The lag has no upper limit, so the sum may not fit into int.
        return (int)Math.Min((long)minute + lagMinutes, int.MaxValue);
    }
    private static int? FindEarliestStart(PlanningDependency dependency, PlanState plan)
    {
        int? afterCompleted = null;
        if(dependency.PredecessorCompletedAt is DateTimeOffset completedAt)
        {
            afterCompleted = AddLag(plan.Conditions.MinuteOf(completedAt), dependency.LagMinutes);
        }
        PlannedAssignment? predecessor = plan.Find(dependency.PredecessorId);
        int? afterPlanned = predecessor is null ? null : AddLag(predecessor.End, dependency.LagMinutes);
        return Earlier(afterCompleted, afterPlanned);

        static int? Earlier(int? first, int? second)
        {
            if(first is null)
            {
                return second;
            }
            if(second is null)
            {
                return first;
            }
            return Math.Min(first.Value, second.Value);
        }
    }
    #endregion

    #region Base
    public override string Code
    {
        get => "I8";
    }
    public override string? UnscheduledReason
    {
        get => UnscheduledReasons.DependencyUnmet;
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
        return "A predecessor is neither completed nor planned early enough in this plan.";
    }
    public override StartWindows Restrict(PlanningBlock block, InstrumentSlot slot, PlanState plan, StartWindows starts)
    {
        foreach(PlanningDependency dependency in block.Dependencies)
        {
            if(FindEarliestStart(dependency, plan) is not int earliest)
            {
                return StartWindows.None;
            }
            starts = starts.Within(earliest, int.MaxValue);
        }
        return starts;
    }
    #endregion
}