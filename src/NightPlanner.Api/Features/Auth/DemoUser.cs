namespace NightPlanner.Api.Features.Auth;

/// <summary>User available without a password for demonstration.</summary>
/// <param name="UserId">Identifier of the user.</param>
/// <param name="Role">Role of the user.</param>
internal sealed record DemoUser(string UserId, string Role);