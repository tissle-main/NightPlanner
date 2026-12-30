namespace NightPlanner.Web.Models;

/// <summary>Access token issued by the API.</summary>
/// <param name="AccessToken">Token to send with the requests.</param>
/// <param name="TokenType">Authentication scheme of the token.</param>
public sealed record TokenResponse(string AccessToken, string TokenType);