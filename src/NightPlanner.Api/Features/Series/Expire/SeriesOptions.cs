namespace NightPlanner.Api.Features.Series.Expire;

internal sealed class SeriesOptions
{
    #region Static
    public const string SectionName = "Series";
    #endregion

    #region Instance
    public TimeSpan ExpiryInterval { get; init; } = TimeSpan.FromMinutes(5);
    #endregion
}