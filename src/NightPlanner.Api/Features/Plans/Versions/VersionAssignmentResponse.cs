using NightPlanner.Domain.Plans;

namespace NightPlanner.Api.Features.Plans.Versions;

internal sealed record VersionAssignmentResponse(int ObId, int TelescopeId, int InstrumentId, DateTimeOffset Start, DateTimeOffset End)
{
    #region Static
    public static VersionAssignmentResponse From(PlanVersionAssignment assignment)
    {
        return new VersionAssignmentResponse(
            ObId: assignment.ObservationBlockId,
            TelescopeId: assignment.TelescopeId,
            InstrumentId: assignment.InstrumentId,
            Start: assignment.Start,
            End: assignment.End
        );
    }
    #endregion
}