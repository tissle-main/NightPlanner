using NightPlanner.Domain.ObservationBlocks;

namespace NightPlanner.Planning.Snapshots;

/// <summary>Turns the data of a published plan into the data for planning it anew.</summary>
internal static class UnplannedSnapshot
{
    /// <summary>Returns the snapshot as if the plan had not been published: its scheduled blocks wait again and their minutes are free.</summary>
    /// <param name="snapshot">Planning data of the night.</param>
    /// <param name="published">Assignments of the published plan.</param>
    /// <returns>The snapshot as if the plan had not been published: its scheduled blocks wait again and their minutes are free.</returns>
    public static PlanningSnapshot WithoutPlan(this PlanningSnapshot snapshot, IReadOnlyList<DraftAssignment> published)
    {
        //The rules describe a plan that is not counted anywhere yet, while the blocks of a published plan are already scheduled
        //and charged to the quota. A block that has started or finished keeps its status, but its minutes are returned as well.
        HashSet<int> own = published.Select(a => a.BlockId).ToHashSet();
        IEnumerable<PlanningBlock> chargedBlocks = snapshot.Blocks.Where(b => own.Contains(b.Id) && !b.IsTargetOfOpportunity);
        Dictionary<int, int> charged = chargedBlocks.GroupBy(b => b.ProgramId!.Value).ToDictionary(
            keySelector: g => g.Key,
            elementSelector: g => g.Sum(b => b.DurationMinutes)
        );
        return snapshot with
        {
            Blocks = snapshot.Blocks.Select(ToUnplanned).ToList(),
            Programs = snapshot.Programs.Select(ToUncharged).ToList(),
        };

        PlanningBlock ToUnplanned(PlanningBlock block)
        {
            bool scheduledHere = own.Contains(block.Id) && block.Status == ObservationBlockStatus.Scheduled;
            return scheduledHere ? block with { Status = ObservationBlockStatus.Pending } : block;
        }

        PlanningProgram ToUncharged(PlanningProgram program)
        {
            return program with
            {
                RemainingMinutes = program.RemainingMinutes + charged.GetValueOrDefault(program.Id),
            };
        }
    }
}