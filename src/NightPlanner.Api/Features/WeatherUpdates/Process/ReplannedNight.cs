using NightPlanner.Api.Features.Plans;
using NightPlanner.Planning.Replanning;

namespace NightPlanner.Api.Features.WeatherUpdates.Process;

internal sealed record ReplannedNight(OpenedPlan Opened, NightRemoval Removal, NightRefill Refill, int Unchanged)
{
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