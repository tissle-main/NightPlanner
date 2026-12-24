namespace NightPlanner.Api.Features.Plans.Versions;

internal sealed record PlanVersionDetailsResponse(PlanVersionResponse Version, IReadOnlyList<VersionAssignmentResponse> Assignments);