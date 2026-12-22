using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning;

public static class NightPlanChecker
{
    private static PlanningSnapshot WithoutPublishedPlan(PlanningSnapshot snapshot, IReadOnlyList<DraftAssignment> published)
    {
        //The rules describe a plan that is not counted anywhere yet, while the blocks of a published plan are already scheduled
        //and charged to the quota. A block that has started or finished keeps its status, but its minutes are returned as well.
        HashSet<int> own = published.Select(a => a.BlockId).ToHashSet();
        Dictionary<int, int> charged = snapshot.Blocks.Where(b => own.Contains(b.Id)).GroupBy(b => b.ProgramId).ToDictionary(
            keySelector: g => g.Key,
            elementSelector: g => g.Sum(b => b.DurationMinutes)
        );
        return snapshot with
        {
            Blocks = snapshot.Blocks.Select(ToUnplanned).ToList(),
            Programs = snapshot.Programs.Select(ToUncharged).ToList(),
        };

        PlanningBlock ToUnplanned(PlanningBlock block)
        {
            bool scheduledHere = own.Contains(block.Id) && block.Status == ObservationBlockStatus.Scheduled;
            return scheduledHere ? block with { Status = ObservationBlockStatus.Pending } : block;
        }

        PlanningProgram ToUncharged(PlanningProgram program)
        {
            return program with
            {
                RemainingMinutes = program.RemainingMinutes + charged.GetValueOrDefault(program.Id),
            };
        }
    }
    public static IReadOnlyList<RuleViolation> Check(PlanningSnapshot snapshot, IReadOnlyList<DraftAssignment> assignments)
    {
        NightConditions conditions = new(snapshot);
        Dictionary<int, PlanningBlock> blocks = snapshot.Blocks.ToDictionary(b => b.Id);
        PlanState plan = new(conditions);
        foreach(DraftAssignment assignment in assignments)
        {
            plan.Add(new PlannedAssignment(
                Block: blocks[assignment.BlockId],
                Slot: new InstrumentSlot(assignment.TelescopeId, assignment.InstrumentId),
                Start: conditions.MinuteOf(assignment.Start),
                End: conditions.MinuteOf(assignment.End)
            ));
        }
        return RuleSet.Standard.Check(plan);
    }
    public static IReadOnlyList<RuleViolation> CheckChange(
        PlanningSnapshot snapshot,
        IReadOnlyList<DraftAssignment> published,
        IReadOnlyList<DraftAssignment> changed
    )
    {
        PlanningSnapshot unplanned = WithoutPublishedPlan(snapshot, published);
        HashSet<DraftAssignment> untouched = published.Intersect(changed).ToHashSet();
        HashSet<int> untouchedBlocks = untouched.Select(a => a.BlockId).ToHashSet();
        HashSet<(string Rule, int BlockId, int? ConflictsWith)> known = Check(unplanned, published).Select(KeyOf).ToHashSet();

        //A plan can become invalid without a change to it: the forecast gets worse, a block starts and is in the past now.
        //Such an assignment must not block the changes of the others, but a changed one has to follow every rule.
        return Check(unplanned, changed).Where(v => !IsKnown(v)).ToList();

        bool IsKnown(RuleViolation violation)
        {
            bool otherUntouched = violation.ConflictsWith is not int other || untouchedBlocks.Contains(other);
            return untouchedBlocks.Contains(violation.BlockId) && otherUntouched && known.Contains(KeyOf(violation));
        }

        static (string Rule, int BlockId, int? ConflictsWith) KeyOf(RuleViolation violation)
        {
            return (violation.Rule, violation.BlockId, violation.ConflictsWith);
        }
    }
}