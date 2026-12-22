using NightPlanner.Domain.Plans;
using NightPlanner.Planning;

namespace NightPlanner.Api.Features.Plans;

internal static class PlanAssignments
{
    public static IReadOnlyList<DraftAssignment> ToChecked(this NightPlan plan)
    {
        return plan.Assignments.Select(a => new DraftAssignment(a.ObservationBlockId, a.TelescopeId, a.InstrumentId, a.Start, a.End)).ToList();
    }
}