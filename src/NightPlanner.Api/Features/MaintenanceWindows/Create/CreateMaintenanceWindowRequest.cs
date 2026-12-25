namespace NightPlanner.Api.Features.MaintenanceWindows.Create;

internal sealed record CreateMaintenanceWindowRequest(DateTimeOffset? Start, DateTimeOffset? End);