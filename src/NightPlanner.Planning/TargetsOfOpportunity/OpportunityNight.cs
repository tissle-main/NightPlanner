using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Scoring;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.Strategies;

namespace NightPlanner.Planning.TargetsOfOpportunity;

internal sealed class OpportunityNight
{
    #region Static
    private static readonly RuleSet Rules = RuleSet.Standard;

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
    private readonly PlanningBlock block;
    private readonly NightConditions conditions;
    private readonly PlanState plan;
    private readonly DisplacementSearch search;

    public Displacement? Cheapest { get; }
    public IReadOnlyList<TelescopeRejection> Rejections { get; }
    public DateTimeOffset? CheapestStart
    {
        get => Cheapest is null ? null : this.conditions.TimeOf(Cheapest.Start);
    }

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
    private Displacement? FindCheapestOn(IEnumerable<InstrumentSlot> slots)
    {
        //Slots are ordered by identifiers and the sort is stable, so ties go to the smaller ones.
        IEnumerable<Displacement?> found = slots.Select(
            s => this.search.FindCheapest(this.block, s, Rules.RestrictByConditions(this.block, s, this.plan))
        );
        return found.OfType<Displacement>().OrderBy(d => d.Cost).ThenBy(d => d.Start).FirstOrDefault();
    }
    private string FindReason(IReadOnlyList<InstrumentSlot> slots)
    {
        if(slots.Any(s => !Rules.RestrictByConditions(this.block, s, this.plan).IsEmpty))
        {
            return UnscheduledReasons.NoFreeTime;
        }
        return BlockingRule.Find(this.block, slots, Rules, this.plan)?.UnscheduledReason ?? RejectionReasons.InstrumentUnavailable;
    }
    private DraftAssignment ToDraft(PlannedAssignment assignment)
    {
        return new DraftAssignment(
            BlockId: assignment.Block.Id,
            TelescopeId: assignment.Slot.TelescopeId,
            InstrumentId: assignment.Slot.InstrumentId,
            Start: this.conditions.TimeOf(assignment.Start),
            End: this.conditions.TimeOf(assignment.End)
        );
    }
    private decimal ValueOf(IEnumerable<PlannedAssignment> assignments)
    {
        return ObservationScore.PlanValue(assignments.Select(a => (this.conditions.ScoreOf(a.Block), a.Block.DurationMinutes)));
    }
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
            Assignment: ToDraft(added),
            DisplacedValue: ValueOf(displaced),
            Displaced: displaced.Select(ToDisplaced).ToList()
        );

        DisplacedAssignment ToDisplaced(PlannedAssignment previous)
        {
            PlannedAssignment? replacement = this.plan.Find(previous.Block.Id);
            return new DisplacedAssignment(
                Previous: ToDraft(previous),
                Value: ValueOf([previous]),
                Overlaps: overlappedIds.Contains(previous.Block.Id),
                Replacement: replacement is null ? null : ToDraft(replacement)
            );
        }
    }
    #endregion
}