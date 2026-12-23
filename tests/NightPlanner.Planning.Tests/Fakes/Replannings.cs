using CsCheck;
using NightPlanner.Planning.Replanning;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.TargetsOfOpportunity;

namespace NightPlanner.Planning.Tests.Fakes;

internal static class Replannings
{
    public static Gen<PublishedNight> Nights { get; } = Gen.Select(
        gen1: RandomNights.Snapshots,
        gen2: RandomNights.Snapshots,
        gen3: Gen.Int[-30, 150],
        gen4: Opportunities.Blocks
    ).Select(
        selector: static PublishedNight(PlanningSnapshot snapshot, PlanningSnapshot other, int now, PlanningBlock opportunity) =>
        {
            //A published plan, in some nights with a target of opportunity, and then another forecast.
            PublishedNight night = Opportunities.BuildAndPublish(snapshot, now);
            OpportunityPlacement? placement = OpportunityPlanner.Plan([night], opportunity, CancellationToken.None).Placement;
            if(placement is not null)
            {
                night = Opportunities.Apply(night, opportunity, placement, night.Snapshot.Now);
            }
            return night with
            {
                Snapshot = night.Snapshot with
                {
                    Weather = other.Weather,
                },
            };
        }
    );

    public static NightRemoval Remove(PublishedNight night)
    {
        return NightReplanner.RemoveViolating(night, RuleCodes.Weather, CancellationToken.None);
    }
    public static PublishedNight Without(PublishedNight night, NightRemoval removal)
    {
        HashSet<int> removed = removal.Removed.Select(r => r.Assignment.BlockId).ToHashSet();
        List<DraftAssignment> kept = night.Assignments.Where(a => !removed.Contains(a.BlockId)).ToList();
        return Opportunities.Publish(night.Snapshot.WithoutPlan(night.Assignments), kept, night.Snapshot.Now);
    }
    public static NightRefill Fill(PublishedNight night)
    {
        return NightReplanner.Fill(night, CancellationToken.None);
    }
}