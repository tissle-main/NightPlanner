namespace NightPlanner.Api.Infrastructure.Errors;

internal sealed record RequestError(string Path, string Code, string Message);