using System.Diagnostics;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Scoring;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.Strategies;

namespace NightPlanner.Planning;

public static class NightPlanBuilder
{
    private static string? FindReason(PlanningBlock block, RuleSet rules, PlanState plan)
    {
        IPlanningRule blocking = BlockingRule.Find(block, plan.Conditions.Slots, rules, plan)
            ?? throw new UnreachableException($"Observation block {block.Id} still fits into the plan.");
        return blocking.UnscheduledReason;
    }
    public static NightPlanDraft Build(PlanningSnapshot snapshot, string strategyName, CancellationToken cancellationToken)
    {
        IPlanningStrategy strategy = PlanningStrategies.All.Single(s => s.Name == strategyName);
        NightConditions conditions = new(snapshot);
        PlanState plan = new(conditions);
        strategy.Fill(plan, new PlacementSearch(RuleSet.Standard, plan), cancellationToken);

        List<UnscheduledBlock> unscheduled = [];
        foreach(PlanningBlock block in Unplanned())
        {
            cancellationToken.ThrowIfCancellationRequested();

            //Without a reason the block is not considered this night: no installed instrument covers its requirements.
            if(FindReason(block, RuleSet.Standard, plan) is string reason)
            {
                unscheduled.Add(new UnscheduledBlock(block.Id, reason));
            }
        }
        IReadOnlyList<PlannedAssignment> assignments = plan.Assignments;
        return new NightPlanDraft(
            Assignments: assignments.Select(ToDraft).ToList(),
            Unscheduled: unscheduled,
            PlanValue: ObservationScore.PlanValue(assignments.Select(a => (conditions.ScoreOf(a.Block), a.Block.DurationMinutes)))
        );

        IEnumerable<PlanningBlock> Unplanned()
        {
            return snapshot.Blocks.Where(b => plan.Find(b.Id) is null).OrderBy(b => b.Id);
        }

        DraftAssignment ToDraft(PlannedAssignment assignment)
        {
            return new DraftAssignment(
                BlockId: assignment.Block.Id,
                TelescopeId: assignment.Slot.TelescopeId,
                InstrumentId: assignment.Slot.InstrumentId,
                Start: conditions.TimeOf(assignment.Start),
                End: conditions.TimeOf(assignment.End)
            );
        }
    }
}