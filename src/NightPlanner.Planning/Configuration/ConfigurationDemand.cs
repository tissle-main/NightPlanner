using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Configuration;

public static class ConfigurationDemand
{
    public static IReadOnlyList<ConfigurationPair> Of(PlanningSnapshot snapshot, CancellationToken cancellationToken)
    {
        //The snapshot lists every compatible instrument of a telescope as an installed one, so the pairs are the slots of the night.
        NightConditions conditions = new(snapshot);
        PlanState empty = new(conditions);
        Dictionary<InstrumentSlot, long> demand = conditions.Slots.ToDictionary(s => s, _ => 0L);
        foreach(PlanningBlock block in snapshot.Blocks.Where(IsDemanded))
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach(InstrumentSlot slot in conditions.Slots)
            {
                if(!RuleSet.Coverage.RestrictByConditions(block, slot, empty).IsEmpty)
                {
                    demand[slot] += conditions.ValueOf(block);
                }
            }
        }
        return conditions.Slots.Select(s => new ConfigurationPair(s.TelescopeId, s.InstrumentId, demand[s])).ToList();

        static bool IsDemanded(PlanningBlock block)
        {
            return block.Status == ObservationBlockStatus.Pending && !block.IsTargetOfOpportunity;
        }
    }
}