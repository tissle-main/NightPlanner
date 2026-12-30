using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.Strategies;

namespace NightPlanner.Planning.TargetsOfOpportunity;

/// <summary>Search for a place for a target of opportunity in one published plan.</summary>
internal sealed class OpportunityNight
{
    #region Static
    /// <summary>Rules that the changed plan has to follow.</summary>
    private static readonly RuleSet Rules = RuleSet.Standard;

    /// <summary>Returns the snapshot with only the blocks of the plan.</summary>
    /// <param name="night">Night with its published plan.</param>
    /// <returns>The snapshot with only the blocks of the plan.</returns>
    private static PlanningSnapshot WithAssignedBlocks(PublishedNight night)
    {
        //The free time is offered only to the displaced blocks, not to everything that waits for a plan.
        HashSet<int> assigned = night.Assignments.Select(a => a.BlockId).ToHashSet();
        return night.Snapshot with
        {
            Blocks = night.Snapshot.Blocks.Where(b => assigned.Contains(b.Id)).ToList(),
        };
    }
    #endregion

    #region Instance
    /// <summary>Target of opportunity to place.</summary>
    private readonly PlanningBlock block;

    /// <summary>Conditions of the night.</summary>
    private readonly NightConditions conditions;

    /// <summary>State of the published plan.</summary>
    private readonly PlanState plan;

    /// <summary>Search for the cheapest place.</summary>
    private readonly DisplacementSearch search;

    /// <summary>Cheapest place of the night; null when there is none.</summary>
    public Displacement? Cheapest { get; }

    /// <summary>Telescopes that cannot take the block, with the reasons.</summary>
    public IReadOnlyList<TelescopeRejection> Rejections { get; }

    /// <summary>Start of the cheapest place, UTC; null when there is none.</summary>
    public DateTimeOffset? CheapestStart
    {
        get => Cheapest is null ? null : this.conditions.TimeOf(Cheapest.Start);
    }

    /// <summary>Opens the plan and looks for the cheapest place on every telescope.</summary>
    /// <param name="night">Night with its published plan.</param>
    /// <param name="block">Target of opportunity to place.</param>
    public OpportunityNight(PublishedNight night, PlanningBlock block)
    {
        this.block = block;
        this.conditions = new NightConditions(WithAssignedBlocks(night).WithoutPlan(night.Assignments));
        this.plan = PlanState.Of(this.conditions, night.Assignments);
        this.search = new DisplacementSearch(Rules, this.plan, FindMovable(night.Snapshot));

        List<TelescopeRejection> rejections = [];
        foreach(PlanningTelescope telescope in night.Snapshot.Telescopes.OrderBy(t => t.Id))
        {
            List<InstrumentSlot> slots = this.conditions.Slots.Where(s => s.TelescopeId == telescope.Id).ToList();
            if(FindCheapestOn(slots) is not Displacement displacement)
            {
                rejections.Add(new TelescopeRejection(this.conditions.Snapshot.NightDate, telescope.Id, FindReason(slots)));
                continue;
            }
            if(IsBetter(displacement, Cheapest))
            {
                Cheapest = displacement;
            }
        }
        Rejections = rejections;

        static bool IsBetter(Displacement candidate, Displacement? current)
        {
            return current is null || (candidate.Cost, candidate.Start).CompareTo((current.Cost, current.Start)) < 0;
        }
    }

    /// <summary>Returns the assignments that can be displaced: scheduled, not urgent and not started.</summary>
    /// <param name="published">Planning data of the night with the statuses of the published plan.</param>
    /// <returns>The assignments that can be displaced: scheduled, not urgent and not started.</returns>
    private Dictionary<int, PlannedAssignment> FindMovable(PlanningSnapshot published)
    {
        //The statuses come from the published plan: in the snapshot without the plan its scheduled blocks are pending.
        int now = this.conditions.MinuteOf(published.Now);
        IEnumerable<PlanningBlock> replaceable = published.Blocks.Where(
            b => b.Status == ObservationBlockStatus.Scheduled && !b.IsTargetOfOpportunity
        );
        IEnumerable<PlannedAssignment> assigned = replaceable.Select(b => this.plan.Find(b.Id)).OfType<PlannedAssignment>();
        return assigned.Where(a => a.Start >= now).ToDictionary(a => a.Block.Id);
    }

    /// <summary>Returns the cheapest place among the slots of a telescope.</summary>
    /// <param name="slots">Slots of one telescope.</param>
    /// <returns>The cheapest place, or null when there is none.</returns>
    private Displacement? FindCheapestOn(IEnumerable<InstrumentSlot> slots)
    {
        //Slots are ordered by identifiers and the sort is stable, so ties go to the smaller ones.
        IEnumerable<Displacement?> found = slots.Select(
            s => this.search.FindCheapest(this.block, s, Rules.RestrictByConditions(this.block, s, this.plan))
        );
        return found.OfType<Displacement>().OrderBy(d => d.Cost).ThenBy(d => d.Start).FirstOrDefault();
    }

    /// <summary>Returns why the telescope cannot take the block.</summary>
    /// <param name="slots">Slots of one telescope.</param>
    /// <returns>Code of the reason.</returns>
    private string FindReason(IReadOnlyList<InstrumentSlot> slots)
    {
        if(slots.Any(s => !Rules.RestrictByConditions(this.block, s, this.plan).IsEmpty))
        {
            return UnscheduledReasons.NoFreeTime;
        }
        return BlockingRule.Find(this.block, slots, Rules, this.plan)?.UnscheduledReason ?? RejectionReasons.InstrumentUnavailable;
    }

    /// <summary>Puts the block into the chosen place and looks for new places for the displaced ones.</summary>
    /// <param name="chosen">Chosen place of the block.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The place of the block with the displaced assignments.</returns>
    public OpportunityPlacement Place(Displacement chosen, CancellationToken cancellationToken)
    {
        PlannedAssignment added = new(this.block, chosen.Slot, chosen.Start, chosen.Start + this.block.DurationMinutes);
        IReadOnlyList<PlannedAssignment> overlapped = this.search.OverlappedBy(added);
        IReadOnlyList<PlannedAssignment> displaced = this.search.WithDependents(overlapped);
        foreach(PlannedAssignment assignment in displaced)
        {
            this.plan.Remove(assignment.Block.Id);
        }
        this.plan.Add(added);

        new GreedyFill(this.plan, new PlacementSearch(Rules, this.plan)).Run(cancellationToken);
        HashSet<int> overlappedIds = overlapped.Select(a => a.Block.Id).ToHashSet();
        return new OpportunityPlacement(
            NightDate: this.conditions.Snapshot.NightDate,
            Assignment: this.conditions.ToDraft(added),
            DisplacedValue: this.conditions.PlanValueOf(displaced),
            Displaced: displaced.Select(ToDisplaced).ToList()
        );

        DisplacedAssignment ToDisplaced(PlannedAssignment previous)
        {
            PlannedAssignment? replacement = this.plan.Find(previous.Block.Id);
            return new DisplacedAssignment(
                Previous: this.conditions.ToDraft(previous),
                Value: this.conditions.PlanValueOf([previous]),
                Overlaps: overlappedIds.Contains(previous.Block.Id),
                Replacement: replacement is null ? null : this.conditions.ToDraft(replacement)
            );
        }
    }
    #endregion
}