using System.Diagnostics;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Strategies;

namespace NightPlanner.Planning.Ordering;

/// <summary>Search for a better order of the observations of one telescope.</summary>
internal sealed class TelescopeOrder
{
    #region Static
    /// <summary>Returns the time required between each ordered pair of assignments, in minutes.</summary>
    /// <param name="assignments">Assignments of one telescope.</param>
    /// <param name="rules">Rules of planning.</param>
    /// <param name="conditions">Conditions of the night.</param>
    /// <returns>The time required between each ordered pair of assignments, in minutes.</returns>
    private static int[,] MeasureGaps(List<PlannedAssignment> assignments, RuleSet rules, NightConditions conditions)
    {
        //Only for the assignments of one telescope: a matrix of all targets would have millions of values, almost all of them unused.
        int[,] gaps = new int[assignments.Count, assignments.Count];
        for(int from = 0; from < assignments.Count; from++)
        {
            for(int to = 0; to < assignments.Count; to++)
            {
                if(from != to)
                {
                    gaps[from, to] = rules.GapAfter(assignments[from], assignments[to], conditions);
                }
            }
        }
        return gaps;
    }
    #endregion

    #region Instance
    /// <summary>Plan that is being improved.</summary>
    private readonly PlanState plan;

    /// <summary>Search for possible starts.</summary>
    private readonly PlacementSearch search;

    /// <summary>Initial assignments of the telescope, ordered by start.</summary>
    private readonly List<PlannedAssignment> assignments;

    /// <summary>Starts that the conditions of the night allow for each assignment.</summary>
    private readonly List<StartWindows> possibleStarts;

    /// <summary>Assignments of other telescopes that depend on the ones of this telescope.</summary>
    private readonly IReadOnlyList<PlannedAssignment> dependentsElsewhere;

    /// <summary>Time required between each ordered pair of assignments, in minutes.</summary>
    private readonly int[,] gaps;

    /// <summary>Collects what does not change while the orders are compared.</summary>
    /// <param name="telescopeId">Telescope whose observations are reordered.</param>
    /// <param name="plan">Plan whose telescope is optimized.</param>
    /// <param name="search">Search with the possible starts of the blocks.</param>
    /// <param name="rules">Rules of planning.</param>
    public TelescopeOrder(int telescopeId, PlanState plan, PlacementSearch search, RuleSet rules)
    {
        this.plan = plan;
        this.search = search;
        this.assignments = plan.OnTelescope(telescopeId).OrderBy(a => a.Start).ToList();
        this.possibleStarts = this.assignments.Select(a => search.PossibleStarts(a.Block).Single(s => s.Slot == a.Slot).Starts).ToList();
        HashSet<int> own = this.assignments.Select(a => a.Block.Id).ToHashSet();
        this.dependentsElsewhere = plan.Assignments.Where(
            a => a.Slot.TelescopeId != telescopeId && a.Block.Dependencies.Any(d => own.Contains(d.PredecessorId))
        ).ToList();
        this.gaps = MeasureGaps(this.assignments, rules, plan.Conditions);
    }

    /// <summary>Returns the overhead of an order, in minutes.</summary>
    /// <param name="order">Positions of the assignments in the order of observation.</param>
    /// <returns>The overhead of an order, in minutes.</returns>
    private int OverheadOf(int[] order)
    {
        int minutes = 0;
        for(int i = 1; i < order.Length; i++)
        {
            minutes += this.gaps[order[i - 1], order[i]];
        }
        return minutes;
    }

    /// <summary>Tells whether the assignment is still possible at its current time.</summary>
    /// <param name="assignment">Assignment to look at.</param>
    /// <returns><c>true</c> if the assignment is still possible at its current time; otherwise, <c>false</c>.</returns>
    private bool CanStay(PlannedAssignment assignment)
    {
        StartWindows start = StartWindows.Of([new StartRange(assignment.Start, assignment.Start)]);
        return !this.search.RestrictAlone(assignment.Block, assignment.Slot, start).IsEmpty;
    }

    /// <summary>Removes the assignments of the telescope from the plan.</summary>
    private void Clear()
    {
        foreach(PlannedAssignment assignment in this.assignments)
        {
            this.plan.Remove(assignment.Block.Id);
        }
    }

    /// <summary>Places the assignments in the given order, or changes nothing when that is not possible.</summary>
    /// <param name="order">Positions of the assignments in the order of observation.</param>
    /// <returns><c>true</c> if the assignments were moved; <c>false</c> if the order is not possible.</returns>
    private bool TryPlace(int[] order)
    {
        //Every block starts as early as it can. For a fixed order nothing is gained by a later start: it only delays the next ones.
        List<PlannedAssignment> placed = [];
        int free = int.MinValue;
        for(int i = 0; i < order.Length; i++)
        {
            if(i > 0)
            {
                free = placed[^1].End + this.gaps[order[i - 1], order[i]];
            }
            PlannedAssignment previous = this.assignments[order[i]];
            StartWindows possible = this.possibleStarts[order[i]].Within(free, int.MaxValue);
            StartWindows starts = this.search.RestrictAlone(previous.Block, previous.Slot, possible);
            if(starts.IsEmpty)
            {
                Undo();
                return false;
            }
            PlannedAssignment moved = previous with
            {
                Start = starts.Earliest,
                End = starts.Earliest + previous.Block.DurationMinutes,
            };
            placed.Add(moved);
            this.plan.Add(moved);
        }
        if(this.dependentsElsewhere.All(CanStay))
        {
            return true;
        }
        Undo();
        return false;

        void Undo()
        {
            foreach(PlannedAssignment assignment in placed)
            {
                this.plan.Remove(assignment.Block.Id);
            }
        }
    }

    /// <summary>Places the best possible order with a smaller overhead and returns it, or null when there is none.</summary>
    /// <param name="order">Positions of the assignments in the order of observation.</param>
    /// <returns>The placed order, or null when there is no better one.</returns>
    private int[]? PlaceBetter(int[] order)
    {
        //The overhead is much cheaper to find than the times, so only the orders that improve it are tried, the best ones first.
        int current = OverheadOf(order);
        IEnumerable<(int[] Order, int Overhead)> moves = OrderMoves.From(order).Select(o => (o, OverheadOf(o)));
        return moves.Where(m => m.Overhead < current).OrderBy(m => m.Overhead).Select(m => m.Order).FirstOrDefault(TryPlace);
    }

    /// <summary>Improves the order while that is possible and tells whether the overhead became smaller.</summary>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns><c>true</c> if the overhead became smaller; otherwise, <c>false</c>.</returns>
    /// <exception cref="UnreachableException">A possible order of the assignments cannot be placed again.</exception>
    public bool Improve(CancellationToken cancellationToken)
    {
        int[] initial = Enumerable.Range(0, this.assignments.Count).ToArray();
        int[] order = initial;
        Clear();
        while(PlaceBetter(order) is int[] better)
        {
            cancellationToken.ThrowIfCancellationRequested();
            order = better;
            Clear();
        }

        //The initial order is always possible: its blocks can only start earlier than they did.
        if(!TryPlace(order))
        {
            throw new UnreachableException("A possible order of the assignments cannot be placed again.");
        }
        return OverheadOf(order) < OverheadOf(initial);
    }
    #endregion
}