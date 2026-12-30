namespace NightPlanner.Api.Features.Reports.TelescopeUtilization;

/// <summary>Report on telescope utilization.</summary>
/// <param name="Items">Rows of the report.</param>
internal sealed record TelescopeUtilizationResponse(IReadOnlyList<TelescopeUtilizationRowResponse> Items);