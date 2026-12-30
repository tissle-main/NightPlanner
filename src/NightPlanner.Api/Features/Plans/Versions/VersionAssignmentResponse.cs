using NightPlanner.Domain.Plans;

namespace NightPlanner.Api.Features.Plans.Versions;

/// <summary>Assignment of a version in a response.</summary>
/// <param name="ObId">Assigned observation block.</param>
/// <param name="TelescopeId">Telescope of the assignment.</param>
/// <param name="InstrumentId">Instrument of the assignment.</param>
/// <param name="Start">Planned start, UTC.</param>
/// <param name="End">Planned end, UTC, exclusive.</param>
internal sealed record VersionAssignmentResponse(int ObId, int TelescopeId, int InstrumentId, DateTimeOffset Start, DateTimeOffset End)
{
    #region Static
    /// <summary>Converts an assignment to a response.</summary>
    /// <param name="assignment">Assignment to convert.</param>
    /// <returns>The converted response.</returns>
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