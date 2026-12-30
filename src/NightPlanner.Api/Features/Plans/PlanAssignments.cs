using NightPlanner.Domain.Plans;
using NightPlanner.Planning;

namespace NightPlanner.Api.Features.Plans;

/// <summary>Converts plans for the rule checks.</summary>
internal static class PlanAssignments
{
    /// <summary>Returns the assignments in the form that the rules check.</summary>
    /// <param name="plan">Plan of the night.</param>
    /// <returns>The assignments in the form that the rules check.</returns>
    public static IReadOnlyList<DraftAssignment> ToChecked(this NightPlan plan)
    {
        return plan.Assignments.Select(a => new DraftAssignment(a.ObservationBlockId, a.TelescopeId, a.InstrumentId, a.Start, a.End)).ToList();
    }
}