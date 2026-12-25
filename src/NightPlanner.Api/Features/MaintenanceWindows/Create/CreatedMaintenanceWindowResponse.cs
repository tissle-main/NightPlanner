using NightPlanner.Api.Features.Plans.Replan;

namespace NightPlanner.Api.Features.MaintenanceWindows.Create;

internal sealed record CreatedMaintenanceWindowResponse(MaintenanceWindowResponse Window, IReadOnlyList<ReplannedNightResponse> Nights);