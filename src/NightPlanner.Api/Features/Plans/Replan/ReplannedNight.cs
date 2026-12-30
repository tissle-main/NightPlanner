using NightPlanner.Planning.Replanning;

namespace NightPlanner.Api.Features.Plans.Replan;

/// <summary>Result of replanning one night.</summary>
/// <param name="Opened">Changed plan.</param>
/// <param name="Removal">Removed assignments.</param>
/// <param name="Refill">Added assignments.</param>
/// <param name="Unchanged">Number of assignments that stayed in place.</param>
internal sealed record ReplannedNight(OpenedPlan Opened, NightRemoval Removal, NightRefill Refill, int Unchanged)
{
    /// <summary>Converts the result to a response.</summary>
    /// <returns>The converted response.</returns>
    public ReplannedNightResponse ToResponse()
    {
        return new ReplannedNightResponse(
            Night: Opened.Night.Date,
            PlanId: Opened.Plan.Id,
            PlanValueBefore: decimal.Round(Removal.PlanValueBefore, 2),
            PlanValueAfter: decimal.Round(Refill.PlanValueAfter, 2),
            Unchanged: Unchanged,
            Removed: Removal.Removed.Select(
                r => new RemovedAssignmentResponse(
                    ObId: r.Assignment.BlockId,
                    TelescopeId: r.Assignment.TelescopeId,
                    InstrumentId: r.Assignment.InstrumentId,
                    Start: r.Assignment.Start,
                    End: r.Assignment.End,
                    Rule: r.Rule
                )
            ).ToList(),
            Added: Refill.Added.Select(a => new AddedAssignmentResponse(a.BlockId, a.TelescopeId, a.InstrumentId, a.Start, a.End)).ToList()
        );
    }
}