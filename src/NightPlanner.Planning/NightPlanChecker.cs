using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning;

/// <summary>Checks existing or changed plans with the full set of rules.</summary>
public static class NightPlanChecker
{
    /// <summary>Returns the blocks whose assignments are the same in both plans.</summary>
    /// <param name="published">Assignments of the published plan before the change.</param>
    /// <param name="changed">Assignments of the plan after the change.</param>
    /// <returns>The blocks whose assignments are the same in both plans.</returns>
    private static HashSet<int> FindUntouched(IReadOnlyList<DraftAssignment> published, IReadOnlyList<DraftAssignment> changed)
    {
        return published.Intersect(changed).Select(a => a.BlockId).ToHashSet();
    }

    /// <summary>Returns the violations of the changed plan, except those that the published plan already has among the excused blocks.</summary>
    /// <param name="snapshot">Planning data of the night.</param>
    /// <param name="published">Assignments of the published plan before the change.</param>
    /// <param name="changed">Assignments of the plan after the change.</param>
    /// <param name="excusedBlocks">Blocks whose earlier violations are not reported.</param>
    /// <returns>The violations of the changed plan, except those that the published plan already has among the excused blocks.</returns>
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

    /// <summary>Returns every violation of the rules in the plan.</summary>
    /// <param name="snapshot">Planning data of the night.</param>
    /// <param name="assignments">Assignments of the plan to check.</param>
    /// <returns>Every violation of the rules in the plan.</returns>
    public static IReadOnlyList<RuleViolation> Check(PlanningSnapshot snapshot, IReadOnlyList<DraftAssignment> assignments)
    {
        return RuleSet.Standard.Check(PlanState.Of(new NightConditions(snapshot), assignments));
    }

    /// <summary>Returns the assignments of a published plan that a new configuration would leave without an instrument.</summary>
    /// <param name="snapshot">Planning data of the night.</param>
    /// <param name="published">Assignments of the published plan before the change.</param>
    /// <returns>The assignments of a published plan that a new configuration would leave without an instrument.</returns>
    public static IReadOnlyList<RuleViolation> CheckConfiguration(PlanningSnapshot snapshot, IReadOnlyList<DraftAssignment> published)
    {
        //The assignments do not change, so a new configuration can only break the rule about the installed instrument.
        return Check(snapshot, published).Where(v => v.Rule == RuleCodes.InstalledInstrument).ToList();
    }

    /// <summary>Returns the violations caused by a manual change of a published plan.</summary>
    /// <param name="snapshot">Planning data of the night.</param>
    /// <param name="published">Assignments of the published plan before the change.</param>
    /// <param name="changed">Assignments of the plan after the change.</param>
    /// <returns>The violations caused by a manual change of a published plan.</returns>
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

    /// <summary>Returns the violations caused by restoring an earlier version of a plan.</summary>
    /// <param name="snapshot">Planning data of the night.</param>
    /// <param name="published">Assignments of the published plan before the change.</param>
    /// <param name="restored">Assignments of the restored version.</param>
    /// <returns>The violations caused by restoring an earlier version of a plan.</returns>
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