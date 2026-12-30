namespace NightPlanner.Api.Features.MaintenanceWindows;

/// <summary>Maintenance window in a response.</summary>
/// <param name="Id">Identifier of the window.</param>
/// <param name="TelescopeId">Telescope under maintenance.</param>
/// <param name="Start">Start of the maintenance, UTC.</param>
/// <param name="End">End of the maintenance, UTC, exclusive.</param>
internal sealed record MaintenanceWindowResponse(int Id, int TelescopeId, DateTimeOffset Start, DateTimeOffset End);