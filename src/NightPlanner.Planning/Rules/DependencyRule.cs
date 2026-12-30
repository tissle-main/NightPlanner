using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

/// <summary>Requires a block to start after all its predecessors end and their lags pass.</summary>
internal sealed class DependencyRule : StartRule
{
    #region Static
    /// <summary>Adds a lag to a minute without an overflow.</summary>
    /// <param name="minute">Minute from the start of the night.</param>
    /// <param name="lagMinutes">Lag to add, in minutes.</param>
    /// <returns>The minute after the lag, limited to the largest possible number.</returns>
    private static int AddLag(int minute, int lagMinutes)
    {
        //The lag has no upper limit, so the sum may not fit into int.
        return (int)Math.Min((long)minute + lagMinutes, int.MaxValue);
    }

    /// <summary>Returns the first minute the dependency allows, or null when the predecessor is neither completed nor planned.</summary>
    /// <param name="dependency">Dependency to check.</param>
    /// <param name="plan">Plan of the night.</param>
    /// <returns>The first minute the dependency allows, or null when the predecessor is neither completed nor planned.</returns>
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
    /// <inheritdoc />
    public override string Code
    {
        get => "I8";
    }

    /// <inheritdoc />
    public override string? UnscheduledReason
    {
        get => UnscheduledReasons.DependencyUnmet;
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
        return "A predecessor is neither completed nor planned early enough in this plan.";
    }

    /// <inheritdoc />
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