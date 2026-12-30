using NightPlanner.Api.Features.Plans.Replan;

namespace NightPlanner.Api.Features.MaintenanceWindows.Create;

/// <summary>Added window with its consequences.</summary>
/// <param name="Window">Added window.</param>
/// <param name="Nights">Nights whose plans were checked, with the changes.</param>
internal sealed record CreatedMaintenanceWindowResponse(MaintenanceWindowResponse Window, IReadOnlyList<ReplannedNightResponse> Nights);