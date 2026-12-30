namespace NightPlanner.Planning.Reports;

/// <summary>How the rows of the utilization report are grouped.</summary>
public enum UtilizationGrouping
{
    /// <summary>One row per telescope.</summary>
    Telescope,

    /// <summary>One row per site.</summary>
    Site,

    /// <summary>One row per calendar week.</summary>
    Week,
}