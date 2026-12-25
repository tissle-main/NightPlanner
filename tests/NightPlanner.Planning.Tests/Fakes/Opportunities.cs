using CsCheck;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.Strategies;
using NightPlanner.Planning.TargetsOfOpportunity;

namespace NightPlanner.Planning.Tests.Fakes;

internal static class Opportunities
{
    public const int FirstId = 1000;

    public static Gen<PlanningBlock> Blocks { get; } = Gen.Select(
        gen1: Gen.Int[1, 18],
        gen2: Gen.Int[0, 200],
        gen3: Gen.Int[0, 200],
        gen4: Gen.Int[1, 3],
        gen5: Gen.Int[0, 2],
        gen6: Gen.Int[20, 60],
        gen7: RandomNights.MoonLimits
    ).Select(
        selector: static PlanningBlock(
            int duration,
            int windowStart,
            int slack,
            int target,
            int capability,
            int cloud,
            (decimal? MaxIllumination, double? MinDistance) moon
        ) =>
        {
            string required = capability == 0 ? "spectroscopy" : "imaging";
            PlanningBlock block = Block(FirstId, duration * 5, windowStart, windowStart + duration * 5 + slack, required);
            return block with
            {
                TargetId = target,
                MaxCloudCover = cloud,
                MaxMoonIllumination = moon.MaxIllumination,
                MinMoonDistanceDeg = moon.MinDistance,
            };
        }
    );

    public static PlanningBlock Block(int id, int duration, int windowStart, int deadline, string capability = "imaging")
    {
        return Nights.Block(id, duration, capability: capability) with
        {
            ProgramId = null,
            EarliestStart = Nights.At(windowStart),
            LatestStart = Nights.At(deadline - duration),
        };
    }
    public static PublishedNight Publish(PlanningSnapshot snapshot, IReadOnlyList<DraftAssignment> assignments, DateTimeOffset now)
    {
        //As after a publication: the planned blocks are scheduled and charged, every second of those that began is in progress.
        Dictionary<int, DraftAssignment> planned = assignments.ToDictionary(a => a.BlockId);
        IEnumerable<PlanningBlock> chargedBlocks = snapshot.Blocks.Where(b => planned.ContainsKey(b.Id) && b.ProgramId is not null);
        Dictionary<int, int> charged = chargedBlocks.GroupBy(b => b.ProgramId!.Value).ToDictionary(g => g.Key, g => g.Sum(b => b.DurationMinutes));
        PlanningSnapshot published = snapshot with
        {
            Now = now,
            Blocks = snapshot.Blocks.Select(AsPublished).ToList(),
            Programs = snapshot.Programs.Select(
                p => p with { RemainingMinutes = p.RemainingMinutes - charged.GetValueOrDefault(p.Id) }
            ).ToList(),
        };
        return new PublishedNight(published, assignments);

        PlanningBlock AsPublished(PlanningBlock block)
        {
            if(!planned.TryGetValue(block.Id, out DraftAssignment? own))
            {
                return block;
            }
            return block with { Status = StatusOf(own) };
        }

        ObservationBlockStatus StatusOf(DraftAssignment assignment)
        {
            bool started = assignment.Start < now && assignment.BlockId % 2 == 0;
            return started ? ObservationBlockStatus.InProgress : ObservationBlockStatus.Scheduled;
        }
    }
    public static PublishedNight BuildAndPublish(PlanningSnapshot snapshot, int now)
    {
        NightPlanDraft draft = NightPlanBuilder.Build(snapshot, PlanningStrategies.Default, optimizeOrder: false, CancellationToken.None);
        return Publish(snapshot, draft.Assignments, Nights.At(now));
    }
    public static PublishedNight Apply(PublishedNight night, PlanningBlock block, OpportunityPlacement placement, DateTimeOffset now)
    {
        HashSet<int> displaced = placement.Displaced.Select(d => d.Previous.BlockId).ToHashSet();
        List<DraftAssignment> assignments = night.Assignments.Where(a => !displaced.Contains(a.BlockId)).ToList();
        assignments.AddRange(placement.Displaced.Select(d => d.Replacement).OfType<DraftAssignment>());
        assignments.Add(placement.Assignment);
        PlanningSnapshot uncharged = night.Snapshot.WithoutPlan(night.Assignments);
        PlanningSnapshot snapshot = uncharged with
        {
            Blocks = [..uncharged.Blocks, block],
        };
        return Publish(snapshot, assignments, now);
    }
}