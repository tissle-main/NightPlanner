namespace NightPlanner.Domain.Series;

/// <summary>State of a series.</summary>
public enum SeriesStatus
{
    /// <summary>The remaining instances can still be observed.</summary>
    Active,

    /// <summary>Too many instances were missed.</summary>
    Failed,
}