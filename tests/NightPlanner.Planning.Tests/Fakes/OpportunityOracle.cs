using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Planning.Scoring;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.TargetsOfOpportunity;

namespace NightPlanner.Planning.Tests.Fakes;

internal static class OpportunityOracle
{
    private static decimal ValueOf(PlanningSnapshot snapshot, PlanningBlock block)
    {
        PlanningProgram program = snapshot.Programs.Single(p => p.Id == block.ProgramId);
        int score = ObservationScore.Of(program.Category, block.EarliestStart is not null, block.SubmittedOn, snapshot.NightDate);
        return score * block.DurationMinutes / 60m;
    }
    private static decimal? FindCost(PublishedNight night, PlanningBlock block, DraftAssignment placed)
    {
        PlanningSnapshot snapshot = night.Snapshot with
        {
            Blocks = [..night.Snapshot.Blocks, block],
        };
        List<DraftAssignment> kept = night.Assignments.ToList();
        List<DraftAssignment> displaced = kept.Where(IsInTheWay).ToList();
        if(!displaced.TrueForAll(IsMovable))
        {
            return null;
        }
        kept.RemoveAll(displaced.Contains);
        while(kept.Find(k => IsMovable(k) && LostPredecessor(k)) is DraftAssignment dependent)
        {
            kept.Remove(dependent);
            displaced.Add(dependent);
        }
        if(!PlanOracle.IsAllowed(snapshot, placed, kept))
        {
            return null;
        }
        return displaced.Sum(d => ValueOf(snapshot, BlockOf(d)));

        PlanningBlock BlockOf(DraftAssignment assignment)
        {
            return snapshot.Blocks.Single(b => b.Id == assignment.BlockId);
        }

        bool IsInTheWay(DraftAssignment other)
        {
            bool shared = other.TelescopeId == placed.TelescopeId || other.InstrumentId == placed.InstrumentId;
            return shared && other.Start < placed.End && placed.Start < other.End;
        }

        bool IsMovable(DraftAssignment other)
        {
            PlanningBlock planned = BlockOf(other);
            return planned.Status == ObservationBlockStatus.Scheduled && planned.ProgramId is not null && other.Start >= snapshot.Now;
        }

        bool LostPredecessor(DraftAssignment assignment)
        {
            return BlockOf(assignment).Dependencies.Any(d => displaced.Exists(o => o.BlockId == d.PredecessorId));
        }
    }
    public static (decimal Cost, DateTimeOffset Start, int TelescopeId)? FindCheapest(PublishedNight night, PlanningBlock block)
    {
        //Tries every minute on every installed instrument.
        List<(decimal Cost, DateTimeOffset Start, int TelescopeId)> found = [];
        foreach(PlanningTelescope telescope in night.Snapshot.Telescopes)
        {
            foreach(PlanningInstrument instrument in telescope.InstalledInstruments)
            {
                for(DateTimeOffset start = night.Snapshot.Night.Start; start < night.Snapshot.Night.End; start = start.AddMinutes(1))
                {
                    DraftAssignment placed = new(block.Id, telescope.Id, instrument.Id, start, start.AddMinutes(block.DurationMinutes));
                    if(FindCost(night, block, placed) is decimal cost)
                    {
                        found.Add((cost, start, telescope.Id));
                    }
                }
            }
        }
        return found.Count == 0 ? null : found.Min();
    }
}