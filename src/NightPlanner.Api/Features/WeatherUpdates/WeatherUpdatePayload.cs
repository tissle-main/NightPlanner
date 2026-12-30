using NightPlanner.Domain.Weather;

namespace NightPlanner.Api.Features.WeatherUpdates;

/// <summary>Weather update as stored in a job.</summary>
/// <param name="SiteId">Site of the forecast.</param>
/// <param name="Hours">Forecast by hour.</param>
internal sealed record WeatherUpdatePayload(int SiteId, IReadOnlyList<ForecastHour> Hours)
{
    /// <summary>Converts the hours to domain objects.</summary>
    /// <returns>The checked forecast by hour.</returns>
    public IReadOnlyList<WeatherForecastHour> ToForecast()
    {
        return Hours.Select(h => h.ToForecast(SiteId)).ToList();
    }

    /// <summary>Tells whether the updates have the same content, whatever the order of the hours.</summary>
    /// <param name="other">Update to compare with.</param>
    /// <returns><c>true</c> if the updates have the same content, whatever the order of the hours; otherwise, <c>false</c>.</returns>
    public bool IsSameAs(WeatherUpdatePayload other)
    {
        return SiteId == other.SiteId && Hours.OrderBy(h => h.Start).SequenceEqual(other.Hours.OrderBy(h => h.Start));
    }
}