using System.Diagnostics;
using NightPlanner.Planning.Ordering;
using NightPlanner.Planning.Rules;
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
    public static NightPlanDraft Build(PlanningSnapshot snapshot, string strategyName, bool optimizeOrder, CancellationToken cancellationToken)
    {
        IPlanningStrategy strategy = PlanningStrategies.All.Single(s => s.Name == strategyName);
        NightConditions conditions = new(snapshot);
        PlanState plan = new(conditions);
        PlacementSearch search = new(RuleSet.Standard, plan);
        strategy.Fill(plan, search, cancellationToken);
        OrderOptimization? optimization = null;
        if(optimizeOrder)
        {
            optimization = new OrderOptimizer(RuleSet.Standard, plan, search).Run(cancellationToken);
        }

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
            Assignments: assignments.Select(conditions.ToDraft).ToList(),
            Unscheduled: unscheduled,
            PlanValue: conditions.PlanValueOf(assignments),
            Optimization: optimization
        );

        IEnumerable<PlanningBlock> Unplanned()
        {
            return snapshot.Blocks.Where(b => plan.Find(b.Id) is null).OrderBy(b => b.Id);
        }
    }
}