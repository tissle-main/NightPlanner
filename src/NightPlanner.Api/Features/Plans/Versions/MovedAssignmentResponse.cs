namespace NightPlanner.Api.Features.Plans.Versions;

/// <summary>Moved block in a comparison of versions.</summary>
/// <param name="ObId">Moved observation block.</param>
/// <param name="From">Previous place.</param>
/// <param name="To">New place.</param>
internal sealed record MovedAssignmentResponse(int ObId, VersionAssignmentResponse From, VersionAssignmentResponse To);