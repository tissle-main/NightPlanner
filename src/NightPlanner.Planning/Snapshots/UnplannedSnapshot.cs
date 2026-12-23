using NightPlanner.Domain.ObservationBlocks;

namespace NightPlanner.Planning.Snapshots;

internal static class UnplannedSnapshot
{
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