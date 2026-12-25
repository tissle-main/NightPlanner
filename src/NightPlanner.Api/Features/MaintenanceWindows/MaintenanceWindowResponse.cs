namespace NightPlanner.Api.Features.MaintenanceWindows;

internal sealed record MaintenanceWindowResponse(int Id, int TelescopeId, DateTimeOffset Start, DateTimeOffset End);