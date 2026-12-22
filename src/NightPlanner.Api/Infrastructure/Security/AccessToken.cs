namespace NightPlanner.Api.Infrastructure.Security;

internal sealed record AccessToken(string Value, DateTimeOffset ExpiresAt);