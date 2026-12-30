namespace NightPlanner.Api.Features.Reports.TelescopeUtilization;

/// <summary>Observed and planned time of a telescope during a night.</summary>
/// <param name="Completed">Time of completed observations, in minutes.</param>
/// <param name="Scheduled">Time of observations that are still planned, in minutes.</param>
internal readonly record struct ObservedMinutes(int Completed, int Scheduled);