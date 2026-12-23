using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning;

public static class NightPlanChecker
{
    public static IReadOnlyList<RuleViolation> Check(PlanningSnapshot snapshot, IReadOnlyList<DraftAssignment> assignments)
    {
        return RuleSet.Standard.Check(PlanState.Of(new NightConditions(snapshot), assignments));
    }
    public static IReadOnlyList<RuleViolation> CheckChange(
        PlanningSnapshot snapshot,
        IReadOnlyList<DraftAssignment> published,
        IReadOnlyList<DraftAssignment> changed
    )
    {
        PlanningSnapshot unplanned = snapshot.WithoutPlan(published);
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