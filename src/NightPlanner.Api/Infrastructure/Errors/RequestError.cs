namespace NightPlanner.Api.Infrastructure.Errors;

/// <summary>Error in a part of a request.</summary>
/// <param name="Path">Path of the field in the request.</param>
/// <param name="Code">Machine-readable code.</param>
/// <param name="Message">Explanation for the user.</param>
internal sealed record RequestError(string Path, string Code, string Message);