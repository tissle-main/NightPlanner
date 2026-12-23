using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.Strategies;

namespace NightPlanner.Planning;

internal static class BlockingRule
{
    public static IPlanningRule? Find(PlanningBlock block, IEnumerable<InstrumentSlot> slots, RuleSet rules, PlanState plan)
    {
        //The first rule after which the block can start at no moment on any of the slots.
        List<SlotStarts> remaining = slots.Select(s => new SlotStarts(s, StartWindows.Any)).ToList();
        foreach(IPlanningRule rule in rules.RulesFor(block))
        {
            IEnumerable<SlotStarts> restricted = remaining.Select(s =>
            {
                return s with
                {
                    Starts = rule.Restrict(block, s.Slot, plan, s.Starts),
                };
            });
            remaining = restricted.Where(s => !s.Starts.IsEmpty).ToList();
            if(remaining.Count == 0)
            {
                return rule;
            }
        }
        return null;
    }
}