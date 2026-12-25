using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning;

public static class NightPlanChecker
{
    private static HashSet<int> FindUntouched(IReadOnlyList<DraftAssignment> published, IReadOnlyList<DraftAssignment> changed)
    {
        return published.Intersect(changed).Select(a => a.BlockId).ToHashSet();
    }
    private static List<RuleViolation> CheckExcept(
        PlanningSnapshot snapshot,
        IReadOnlyList<DraftAssignment> published,
        IReadOnlyList<DraftAssignment> changed,
        HashSet<int> excusedBlocks
    )
    {
        PlanningSnapshot unplanned = snapshot.WithoutPlan(published);
        HashSet<(string Rule, int BlockId, int? ConflictsWith)> known = Check(unplanned, published).Select(KeyOf).ToHashSet();
        return Check(unplanned, changed).Where(v => !IsExcused(v)).ToList();

        bool IsExcused(RuleViolation violation)
        {
            bool otherExcused = violation.ConflictsWith is not int other || excusedBlocks.Contains(other);
            return excusedBlocks.Contains(violation.BlockId) && otherExcused && known.Contains(KeyOf(violation));
        }

        static (string Rule, int BlockId, int? ConflictsWith) KeyOf(RuleViolation violation)
        {
            return (violation.Rule, violation.BlockId, violation.ConflictsWith);
        }
    }
    public static IReadOnlyList<RuleViolation> Check(PlanningSnapshot snapshot, IReadOnlyList<DraftAssignment> assignments)
    {
        return RuleSet.Standard.Check(PlanState.Of(new NightConditions(snapshot), assignments));
    }
    public static IReadOnlyList<RuleViolation> CheckConfiguration(PlanningSnapshot snapshot, IReadOnlyList<DraftAssignment> published)
    {
        //The assignments do not change, so a new configuration can only break the rule about the installed instrument.
        return Check(snapshot, published).Where(v => v.Rule == RuleCodes.InstalledInstrument).ToList();
    }
    public static IReadOnlyList<RuleViolation> CheckChange(
        PlanningSnapshot snapshot,
        IReadOnlyList<DraftAssignment> published,
        IReadOnlyList<DraftAssignment> changed
    )
    {
        //A plan can become invalid without a change to it: the forecast gets worse, a block starts and is in the past now.
        //Such an assignment must not block the changes of the others, but a changed one has to follow every rule.
        return CheckExcept(snapshot, published, changed, FindUntouched(published, changed));
    }
    public static IReadOnlyList<RuleViolation> CheckRollback(
        PlanningSnapshot snapshot,
        IReadOnlyList<DraftAssignment> published,
        IReadOnlyList<DraftAssignment> restored
    )
    {
        //Stricter than a manual change: the restored plan has to follow the current rules as a whole.
        //Only what has already begun cannot be judged by them any more.
        Dictionary<int, ObservationBlockStatus> statuses = snapshot.Blocks.ToDictionary(b => b.Id, b => b.Status);
        HashSet<int> untouched = FindUntouched(published, restored);
        IEnumerable<DraftAssignment> begun = published.Where(a => a.Start < snapshot.Now || IsExecuted(a.BlockId));
        return CheckExcept(snapshot, published, restored, begun.Select(a => a.BlockId).Where(untouched.Contains).ToHashSet());

        bool IsExecuted(int blockId)
        {
            return statuses[blockId] is ObservationBlockStatus.InProgress or ObservationBlockStatus.Completed;
        }
    }
}