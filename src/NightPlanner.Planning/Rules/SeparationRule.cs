using System.Globalization;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

internal abstract class SeparationRule : IPlanningRule
{
    #region Static
    private static string Interval(PlannedAssignment assignment, NightConditions conditions)
    {
        DateTimeOffset start = conditions.TimeOf(assignment.Start);
        DateTimeOffset end = conditions.TimeOf(assignment.End);
        return string.Create(CultureInfo.InvariantCulture, $"{start:HH:mm}-{end:HH:mm}");
    }
    private static bool IsBefore(PlannedAssignment first, PlannedAssignment second)
    {
        return (first.Start, first.Block.Id).CompareTo((second.Start, second.Block.Id)) < 0;
    }
    protected static StartRange ClosestStarts(PlannedAssignment other, int durationMinutes, int gapMinutes)
    {
        //Starts at which a block of this duration would be closer to the other assignment than the gap.
        return new StartRange(other.Start - gapMinutes - durationMinutes + 1, other.End + gapMinutes - 1);
    }
    #endregion

    #region Instance
    protected abstract string Description { get; }
    private StartRange? FindForbidden(PlanningBlock block, InstrumentSlot slot, int durationMinutes, PlannedAssignment other, PlanState plan)
    {
        StartRange? forbidden = ForbiddenStarts(block, slot, durationMinutes, other, plan.Conditions);
        if(AppliesToTargetOfOpportunity)
        {
            return forbidden;
        }
        if(forbidden is not StartRange range)
        {
            return null;
        }
        if(other.Block.IsTargetOfOpportunity)
        {
            return null;
        }

        //A target of opportunity includes the preparation of the telescope, so blocks on its different sides are not adjacent
        //and need no gap between them.
        foreach(PlannedAssignment between in plan.TargetsOfOpportunityOn(slot.TelescopeId))
        {
            if(between.Start >= other.End)
            {
                range = range with
                {
                    Last = Math.Min(range.Last, between.End - 1),
                };
            }
            else if(between.End <= other.Start)
            {
                range = range with
                {
                    First = Math.Max(range.First, between.Start - durationMinutes + 1),
                };
            }
        }
        return range;
    }
    protected abstract IReadOnlyList<PlannedAssignment> Neighbours(InstrumentSlot slot, PlanState plan);
    protected abstract StartRange? ForbiddenStarts(
        PlanningBlock block,
        InstrumentSlot slot,
        int durationMinutes,
        PlannedAssignment other,
        NightConditions conditions
    );
    public int GapAfter(PlannedAssignment previous, PlannedAssignment next, NightConditions conditions)
    {
        //The minutes this rule requires between two adjacent assignments of one telescope.
        StartRange? forbidden = ForbiddenStarts(next.Block, next.Slot, next.Block.DurationMinutes, previous, conditions);
        if(forbidden is StartRange range)
        {
            return range.Last + 1 - previous.End;
        }
        return 0;
    }
    public IEnumerable<Separation> SeparationsOf(PlanningBlock block, InstrumentSlot slot, PlanState plan)
    {
        foreach(PlannedAssignment other in Neighbours(slot, plan))
        {
            if(other.Block.Id == block.Id)
            {
                continue;
            }
            if(FindForbidden(block, slot, block.DurationMinutes, other, plan) is StartRange forbidden)
            {
                yield return new Separation(other, forbidden);
            }
        }
    }
    #endregion

    #region IPlanningRule
    public abstract string Code { get; }
    public abstract bool AppliesToTargetOfOpportunity { get; }
    public string? UnscheduledReason
    {
        get => UnscheduledReasons.NoFreeTime;
    }
    public bool DependsOnPlan
    {
        get => true;
    }

    public StartWindows Restrict(PlanningBlock block, InstrumentSlot slot, PlanState plan, StartWindows starts)
    {
        foreach(Separation separation in SeparationsOf(block, slot, plan))
        {
            if(starts.IsEmpty)
            {
                break;
            }
            starts = starts.Except(separation.Forbidden);
        }
        return starts;
    }
    public IEnumerable<RuleViolation> Check(PlannedAssignment assignment, PlanState plan)
    {
        //A conflicting pair is reported once, by its later assignment.
        int duration = assignment.End - assignment.Start;
        foreach(PlannedAssignment other in Neighbours(assignment.Slot, plan))
        {
            if(!Conflicts(other))
            {
                continue;
            }
            string own = Interval(assignment, plan.Conditions);
            string others = Interval(other, plan.Conditions);
            string message = $"{Description}: {own} on telescope {assignment.Slot.TelescopeId}, {others} on telescope {other.Slot.TelescopeId}.";
            yield return new RuleViolation(Code, assignment.Block.Id, other.Block.Id, message);
        }

        bool Conflicts(PlannedAssignment other)
        {
            if(!IsBefore(other, assignment))
            {
                return false;
            }
            StartRange? forbidden = FindForbidden(assignment.Block, assignment.Slot, duration, other, plan);
            return forbidden is StartRange range && range.Contains(assignment.Start);
        }
    }
    #endregion
}