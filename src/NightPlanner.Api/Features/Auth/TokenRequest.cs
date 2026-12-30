namespace NightPlanner.Api.Features.Auth;

/// <summary>Request for a token.</summary>
/// <param name="UserId">Demo user to sign in as.</param>
internal sealed record TokenRequest(string? UserId);