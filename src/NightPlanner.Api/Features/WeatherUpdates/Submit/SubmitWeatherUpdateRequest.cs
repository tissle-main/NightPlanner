namespace NightPlanner.Api.Features.WeatherUpdates.Submit;

internal sealed record SubmitWeatherUpdateRequest(Guid? UpdateId, IReadOnlyList<ForecastHour?>? Hours)
{
    #region Static
    public const int MaxHours = 168;
    #endregion
}