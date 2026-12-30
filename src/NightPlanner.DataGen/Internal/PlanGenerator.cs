using NightPlanner.Domain.Plans;

namespace NightPlanner.DataGen.Internal;

/// <summary>Turns the generated slots into plans.</summary>
internal static class PlanGenerator
{
    /// <summary>Creates plans with their versions and brings the blocks to the matching statuses.</summary>
    /// <param name="schedule">Generated nights.</param>
    /// <param name="slots">Slots of the planned observations.</param>
    /// <param name="workload">Generated programs and observation blocks.</param>
    /// <param name="seed">Number that determines the generated values.</param>
    /// <returns>The plans and the versions of the published ones.</returns>
    public static (List<NightPlan> Plans, List<PlanVersion> Versions) Generate(
        NightSchedule schedule,
        IReadOnlyList<Slot> slots,
        Workload workload,
        ulong seed
    )
    {
        DataRandom random = new(seed, "plans");
        IEnumerable<(Slot Slot, int BlockId)> placed = slots.Select(
            selector: (Slot Slot, int BlockId)(Slot slot, int index) =>
            {
                return (slot, workload.Blocks[index].Id);
            }
        );
        ILookup<int, (Slot Slot, int BlockId)> byNight = placed.ToLookup(s => s.Slot.Context.Night.Id);
        List<NightPlan> plans = [];
        List<PlanVersion> versions = [];
        foreach(NightContext context in schedule.Nights)
        {
            if(context.Stage == PlanStage.Unplanned)
            {
                continue;
            }
            NightPlan plan = new(context.Night.Id, context.PublishedAt)
            {
                Id = random.NextGuid(),
            };
            foreach((Slot slot, int blockId) in byNight[context.Night.Id])
            {
                plan.Assign(blockId, slot.TelescopeId, slot.Instrument.Id, slot.Start, slot.End);
            }
            versions.Add(plan.Publish(context.PublishedAt));
            if(context.Stage == PlanStage.Completed)
            {
                plan.Close(context.Night.End);
            }
            plans.Add(plan);
        }
        return (plans, versions);
    }
}