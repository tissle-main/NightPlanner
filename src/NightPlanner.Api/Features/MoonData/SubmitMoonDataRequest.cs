namespace NightPlanner.Api.Features.MoonData;

/// <summary>Data about the Moon at a site.</summary>
/// <param name="Hours">Data by hour.</param>
internal sealed record SubmitMoonDataRequest(IReadOnlyList<MoonDataHour?>? Hours)
{
    #region Static
    /// <summary>Largest number of hours in a request.</summary>
    public const int MaxHours = 744;
    #endregion
}