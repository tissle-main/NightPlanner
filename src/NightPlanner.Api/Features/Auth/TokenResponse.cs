namespace NightPlanner.Api.Features.Auth;

internal sealed record TokenResponse(string AccessToken, string TokenType, DateTimeOffset ExpiresAt);