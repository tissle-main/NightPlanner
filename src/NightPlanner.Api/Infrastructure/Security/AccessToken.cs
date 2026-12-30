namespace NightPlanner.Api.Infrastructure.Security;

/// <summary>Issued access token.</summary>
/// <param name="Value">Encoded token.</param>
/// <param name="ExpiresAt">Moment when the token expires.</param>
internal sealed record AccessToken(string Value, DateTimeOffset ExpiresAt);