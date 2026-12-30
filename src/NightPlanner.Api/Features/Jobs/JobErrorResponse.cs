namespace NightPlanner.Api.Features.Jobs;

/// <summary>Error of a failed job.</summary>
/// <param name="Code">Machine-readable code.</param>
/// <param name="Message">Explanation for the user.</param>
internal sealed record JobErrorResponse(string Code, string Message);