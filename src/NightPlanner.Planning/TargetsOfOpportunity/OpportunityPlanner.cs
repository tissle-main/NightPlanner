using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.TargetsOfOpportunity;

/// <summary>Places a target of opportunity in one of the published plans of a site.</summary>
public static class OpportunityPlanner
{
    /// <summary>Chooses the night and telescope that lose the least value, the earliest of equal ones.</summary>
    /// <param name="nights">Nights to choose from, with their published plans.</param>
    /// <param name="block">Target of opportunity to place.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The found place, or the reasons why each telescope cannot take the block.</returns>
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