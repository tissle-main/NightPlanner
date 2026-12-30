namespace NightPlanner.Web.Models;

/// <summary>Demo user that can be chosen in the interface.</summary>
/// <param name="UserId">Identifier of the user.</param>
/// <param name="Role">Role of the user.</param>
public sealed record DemoUser(string UserId, string Role);