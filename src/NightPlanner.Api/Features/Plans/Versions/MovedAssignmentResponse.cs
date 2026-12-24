namespace NightPlanner.Api.Features.Plans.Versions;

internal sealed record MovedAssignmentResponse(int ObId, VersionAssignmentResponse From, VersionAssignmentResponse To);