using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.TargetsOfOpportunity;

public static class OpportunityPlanner
{
    public static OpportunityOutcome Plan(IReadOnlyList<PublishedNight> nights, PlanningBlock block, CancellationToken cancellationToken)
    {
        List<TelescopeRejection> rejections = [];
        List<OpportunityNight> possible = [];
        foreach(PublishedNight published in nights)
        {
            cancellationToken.ThrowIfCancellationRequested();
            OpportunityNight night = new(published, block);
            rejections.AddRange(night.Rejections);
            if(night.Cheapest is not null)
            {
                possible.Add(night);
            }
        }

        //Every night resolves the ties between its telescopes, and nights of one site never share a start.
        OpportunityNight? best = possible.OrderBy(n => n.Cheapest!.Cost).ThenBy(n => n.CheapestStart).FirstOrDefault();
        if(best is null)
        {
            return new OpportunityOutcome(Placement: null, rejections);
        }
        return new OpportunityOutcome(best.Place(best.Cheapest!, cancellationToken), rejections);
    }
}