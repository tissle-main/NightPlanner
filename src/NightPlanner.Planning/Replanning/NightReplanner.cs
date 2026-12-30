using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.Strategies;

namespace NightPlanner.Planning.Replanning;

/// <summary>Adapts a published plan to changed conditions with as few changes as possible.</summary>
public static class NightReplanner
{
    /// <summary>Creates the state of the plan for further changes.</summary>
    /// <param name="night">Night with its published plan.</param>
    /// <returns>The state of the plan.</returns>
    private static PlanState Open(PublishedNight night)
    {
        return PlanState.Of(new NightConditions(night.Snapshot.WithoutPlan(night.Assignments)), night.Assignments);
    }

    /// <summary>Returns the blocks that have not started and whose time has not come yet.</summary>
    /// <param name="night">Night with its published plan.</param>
    /// <param name="plan">Plan of the night.</param>
    /// <returns>The blocks that have not started and whose time has not come yet.</returns>
    private static HashSet<int> FindMovable(PublishedNight night, PlanState plan)
    {
        //The statuses come from the published plan: in the snapshot without the plan its scheduled blocks are pending.
        int now = plan.Conditions.MinuteOf(night.Snapshot.Now);
        IEnumerable<int> scheduled = night.Snapshot.Blocks.Where(b => b.Status == ObservationBlockStatus.Scheduled).Select(b => b.Id);
        return scheduled.Where(id => plan.Find(id)?.Start >= now).ToHashSet();
    }

    /// <summary>Returns the values that identify the same violation in two checks.</summary>
    /// <param name="violation">Violation to identify.</param>
    /// <returns>The values that identify the same violation in two checks.</returns>
    private static (string Rule, int BlockId, int? ConflictsWith) KeyOf(RuleViolation violation)
    {
        return (violation.Rule, violation.BlockId, violation.ConflictsWith);
    }

    /// <summary>Removes the assignments that break the given rule and those that become impossible without them.</summary>
    /// <param name="night">Night with its published plan.</param>
    /// <param name="rule">Code of the rule whose violations are removed.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The removed assignments with the value of the plan before the change.</returns>
    public static NightRemoval RemoveViolating(PublishedNight night, string rule, CancellationToken cancellationToken)
    {
        PlanState plan = Open(night);
        decimal valueBefore = plan.Conditions.PlanValueOf(plan.Assignments);
        HashSet<int> movable = FindMovable(night, plan);
        IReadOnlyList<RuleViolation> initial = RuleSet.Standard.Check(plan);
        HashSet<(string Rule, int BlockId, int? ConflictsWith)> known = initial.Select(KeyOf).ToHashSet();

        List<RemovedAssignment> removed = [];
        foreach(RuleViolation violation in Forbidden())
        {
            Remove(violation);
        }

        //A removal can break the rules for the rest: a dependent block loses its predecessor, or two assignments become neighbours
        //without the time to change the instrument or to point the telescope. One at a time, because removing one of them can be enough for the
        //others.
        while(FindConsequence() is RuleViolation consequence)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Remove(consequence);
        }
        return new NightRemoval(removed.OrderBy(r => r.Assignment.Start).ThenBy(r => r.Assignment.BlockId).ToList(), valueBefore);

        IEnumerable<RuleViolation> Forbidden()
        {
            return initial.Where(v => v.Rule == rule && movable.Contains(v.BlockId));
        }

        void Remove(RuleViolation violation)
        {
            removed.Add(new RemovedAssignment(plan.Conditions.ToDraft(plan.Find(violation.BlockId)!), violation.Rule));
            plan.Remove(violation.BlockId);
        }

        RuleViolation? FindConsequence()
        {
            //Without a removal the plan is as published, so there is nothing to follow from it.
            if(removed.Count == 0)
            {
                return null;
            }

            //Violations of one block first: they do not depend on the choice within a pair. In a pair the later assignment gives way.
            IEnumerable<RuleViolation> consequences = RuleSet.Standard.Check(plan).Where(
                v => movable.Contains(v.BlockId) && !known.Contains(KeyOf(v))
            );
            return consequences.OrderBy(v => v.ConflictsWith is not null).ThenByDescending(v => plan.Find(v.BlockId)!.Start).FirstOrDefault();
        }
    }

    /// <summary>Adds blocks to the free time of the plan and leaves the existing assignments in place.</summary>
    /// <param name="night">Night with its published plan.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The added assignments with the new value of the plan.</returns>
    public static NightRefill Fill(PublishedNight night, CancellationToken cancellationToken)
    {
        //Only adds assignments, so everything that is already in the plan keeps its telescope and time.
        PlanState plan = Open(night);
        PlacementSearch search = new(RuleSet.Standard, plan);
        foreach(PlanningBlock block in Opportunities())
        {
            if(search.FindEarliest(block) is PlannedAssignment assignment)
            {
                plan.Add(assignment);
            }
        }
        new GreedyFill(plan, search).Run(cancellationToken);

        HashSet<int> kept = night.Assignments.Select(a => a.BlockId).ToHashSet();
        IReadOnlyList<PlannedAssignment> assignments = plan.Assignments;
        return new NightRefill(
            Added: assignments.Where(a => !kept.Contains(a.Block.Id)).Select(plan.Conditions.ToDraft).ToList(),
            PlanValueAfter: plan.Conditions.PlanValueOf(assignments)
        );

        IEnumerable<PlanningBlock> Opportunities()
        {
            //A target of opportunity has absolute priority, but its score is zero, so the greedy fill would try it last.
            return plan.Conditions.Snapshot.Blocks.Where(b => b.IsTargetOfOpportunity && plan.Find(b.Id) is null).OrderBy(b => b.Id);
        }
    }
}