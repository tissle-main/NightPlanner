namespace NightPlanner.Api.Features.MaintenanceWindows.Create;

/// <summary>Maintenance window to add.</summary>
/// <param name="Start">Start of the maintenance, UTC.</param>
/// <param name="End">End of the maintenance, UTC, exclusive.</param>
internal sealed record CreateMaintenanceWindowRequest(DateTimeOffset? Start, DateTimeOffset? End);