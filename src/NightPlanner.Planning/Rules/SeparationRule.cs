using System.Globalization;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Rules;

/// <summary>Base of the rules that keep a distance between two assignments.</summary>
internal abstract class SeparationRule : IPlanningRule
{
    #region Static
    /// <summary>Formats the time of an assignment for a message.</summary>
    /// <param name="assignment">Assignment to look at.</param>
    /// <param name="conditions">Conditions of the night.</param>
    /// <returns>The start and the end as text.</returns>
    private static string Interval(PlannedAssignment assignment, NightConditions conditions)
    {
        DateTimeOffset start = conditions.TimeOf(assignment.Start);
        DateTimeOffset end = conditions.TimeOf(assignment.End);
        return string.Create(CultureInfo.InvariantCulture, $"{start:HH:mm}-{end:HH:mm}");
    }

    /// <summary>Orders two assignments, so that a conflict of a pair is reported once.</summary>
    /// <param name="first">First assignment.</param>
    /// <param name="second">Second assignment.</param>
    /// <returns><c>true</c> if the first assignment comes earlier; otherwise, <c>false</c>.</returns>
    private static bool IsBefore(PlannedAssignment first, PlannedAssignment second)
    {
        return (first.Start, first.Block.Id).CompareTo((second.Start, second.Block.Id)) < 0;
    }

    /// <summary>Returns the starts that leave less than the required gap before or after the other assignment.</summary>
    /// <param name="other">Assignment that limits the block.</param>
    /// <param name="durationMinutes">Duration of the observation, in minutes.</param>
    /// <param name="gapMinutes">Required gap, in minutes.</param>
    /// <returns>The starts that leave less than the required gap before or after the other assignment.</returns>
    protected static StartRange ClosestStarts(PlannedAssignment other, int durationMinutes, int gapMinutes)
    {
        //Starts at which a block of this duration would be closer to the other assignment than the gap.
        return new StartRange(other.Start - gapMinutes - durationMinutes + 1, other.End + gapMinutes - 1);
    }
    #endregion

    #region Instance
    /// <summary>Explanation of the conflict for the user.</summary>
    protected abstract string Description { get; }

    /// <summary>Returns the starts forbidden by another assignment, taking into account targets of opportunity between them.</summary>
    /// <param name="block">Observation block.</param>
    /// <param name="slot">Telescope with the instrument for the observation.</param>
    /// <param name="durationMinutes">Duration of the observation, in minutes.</param>
    /// <param name="other">Assignment that limits the block.</param>
    /// <param name="plan">Plan of the night.</param>
    /// <returns>The forbidden starts, or null when there are none.</returns>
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

    /// <summary>Returns the assignments that the rule compares with a block on the slot.</summary>
    /// <param name="slot">Telescope with the instrument for the observation.</param>
    /// <param name="plan">Plan of the night.</param>
    /// <returns>The assignments that the rule compares with a block on the slot.</returns>
    protected abstract IReadOnlyList<PlannedAssignment> Neighbours(InstrumentSlot slot, PlanState plan);

    /// <summary>Returns the starts at which the block would be too close to the other assignment, or null when any distance is fine.</summary>
    /// <param name="block">Observation block.</param>
    /// <param name="slot">Telescope with the instrument for the observation.</param>
    /// <param name="durationMinutes">Duration of the observation, in minutes.</param>
    /// <param name="other">Assignment that limits the block.</param>
    /// <param name="conditions">Conditions of the night.</param>
    /// <returns>The starts at which the block would be too close to the other assignment, or null when any distance is fine.</returns>
    protected abstract StartRange? ForbiddenStarts(
        PlanningBlock block,
        InstrumentSlot slot,
        int durationMinutes,
        PlannedAssignment other,
        NightConditions conditions
    );

    /// <summary>Returns the time the rule requires between two adjacent assignments, in minutes.</summary>
    /// <param name="previous">Earlier of the two assignments.</param>
    /// <param name="next">Later of the two assignments.</param>
    /// <param name="conditions">Conditions of the night.</param>
    /// <returns>The time the rule requires between two adjacent assignments, in minutes.</returns>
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

    /// <summary>Returns the forbidden starts for each assignment that limits the block.</summary>
    /// <param name="block">Observation block.</param>
    /// <param name="slot">Telescope with the instrument for the observation.</param>
    /// <param name="plan">Plan of the night.</param>
    /// <returns>The forbidden starts for each assignment that limits the block.</returns>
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
    /// <inheritdoc />
    public abstract string Code { get; }

    /// <inheritdoc />
    public abstract bool AppliesToTargetOfOpportunity { get; }

    /// <inheritdoc />
    public string? UnscheduledReason
    {
        get => UnscheduledReasons.NoFreeTime;
    }

    /// <inheritdoc />
    public bool DependsOnPlan
    {
        get => true;
    }

    /// <inheritdoc />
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

    /// <inheritdoc />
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