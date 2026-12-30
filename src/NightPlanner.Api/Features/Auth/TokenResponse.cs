namespace NightPlanner.Api.Features.Auth;

/// <summary>Issued token.</summary>
/// <param name="AccessToken">Token to send with the requests.</param>
/// <param name="TokenType">Authentication scheme of the token.</param>
/// <param name="ExpiresAt">Moment when the token expires.</param>
internal sealed record TokenResponse(string AccessToken, string TokenType, DateTimeOffset ExpiresAt);