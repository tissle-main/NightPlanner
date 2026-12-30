namespace NightPlanner.Api.Features.Series.Expire;

/// <summary>Settings of series.</summary>
internal sealed class SeriesOptions
{
    #region Static
    /// <summary>Name of the configuration section.</summary>
    public const string SectionName = "Series";
    #endregion

    #region Instance
    /// <summary>Time between two searches for missed instances.</summary>
    public TimeSpan ExpiryInterval { get; init; } = TimeSpan.FromMinutes(5);
    #endregion
}