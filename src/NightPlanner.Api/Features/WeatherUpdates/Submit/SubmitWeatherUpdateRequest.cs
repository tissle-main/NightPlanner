namespace NightPlanner.Api.Features.WeatherUpdates.Submit;

/// <summary>New weather forecast of a site.</summary>
/// <param name="UpdateId">Identifier chosen by the sender, by which repeated updates are recognized.</param>
/// <param name="Hours">Forecast by hour.</param>
internal sealed record SubmitWeatherUpdateRequest(Guid? UpdateId, IReadOnlyList<ForecastHour?>? Hours)
{
    #region Static
    /// <summary>Largest number of hours in an update.</summary>
    public const int MaxHours = 168;
    #endregion
}