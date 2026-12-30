using System.Diagnostics;
using NightPlanner.Planning.Ordering;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.Strategies;

namespace NightPlanner.Planning;

/// <summary>Builds the draft of a plan for one site.</summary>
public static class NightPlanBuilder
{
    /// <summary>Returns why the block is not in the plan, or null when it should not be listed.</summary>
    /// <param name="block">Observation block.</param>
    /// <param name="rules">Rules of planning.</param>
    /// <param name="plan">Plan of the night.</param>
    /// <returns>Code of the reason, or null when the block should not be listed.</returns>
    /// <exception cref="UnreachableException">The block still fits into the plan.</exception>
    private static string? FindReason(PlanningBlock block, RuleSet rules, PlanState plan)
    {
        IPlanningRule blocking = BlockingRule.Find(block, plan.Conditions.Slots, rules, plan)
            ?? throw new UnreachableException($"Observation block {block.Id} still fits into the plan.");
        return blocking.UnscheduledReason;
    }

    /// <summary>Turns a filled plan into a draft with the reasons for the unplanned blocks.</summary>
    /// <param name="plan">Plan of the night.</param>
    /// <param name="optimization">Effect of the order optimization; null when it was not requested.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The draft of the plan.</returns>
    internal static NightPlanDraft Describe(PlanState plan, OrderOptimization? optimization, CancellationToken cancellationToken)
    {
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
            Assignments: assignments.Select(plan.Conditions.ToDraft).ToList(),
            Unscheduled: unscheduled,
            PlanValue: plan.Conditions.PlanValueOf(assignments),
            Optimization: optimization
        );

        IEnumerable<PlanningBlock> Unplanned()
        {
            return plan.Conditions.Snapshot.Blocks.Where(b => plan.Find(b.Id) is null).OrderBy(b => b.Id);
        }
    }

    /// <summary>Builds a draft with the named strategy and optionally improves the order of observations.</summary>
    /// <param name="snapshot">Planning data of the night.</param>
    /// <param name="strategyName">Name of the planning strategy.</param>
    /// <param name="optimizeOrder">Whether to reduce the overhead by changing the order of observations.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The draft of the plan.</returns>
    public static NightPlanDraft Build(PlanningSnapshot snapshot, string strategyName, bool optimizeOrder, CancellationToken cancellationToken)
    {
        IPlanningStrategy strategy = PlanningStrategies.All.Single(s => s.Name == strategyName);
        PlanState plan = new(new NightConditions(snapshot));
        PlacementSearch search = new(RuleSet.Standard, plan);
        strategy.Fill(plan, search, cancellationToken);
        OrderOptimization? optimization = null;
        if(optimizeOrder)
        {
            optimization = new OrderOptimizer(RuleSet.Standard, plan, search).Run(cancellationToken);
        }
        return Describe(plan, optimization, cancellationToken);
    }
}