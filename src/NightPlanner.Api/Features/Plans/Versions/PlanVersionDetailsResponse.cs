namespace NightPlanner.Api.Features.Plans.Versions;

/// <summary>Version of a plan with all its assignments.</summary>
/// <param name="Version">Description of the version.</param>
/// <param name="Assignments">Assignments of the version.</param>
internal sealed record PlanVersionDetailsResponse(PlanVersionResponse Version, IReadOnlyList<VersionAssignmentResponse> Assignments);