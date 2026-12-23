using NightPlanner.Domain.Weather;

namespace NightPlanner.Api.Features.WeatherUpdates;

internal sealed record WeatherUpdatePayload(int SiteId, IReadOnlyList<ForecastHour> Hours)
{
    public IReadOnlyList<WeatherForecastHour> ToForecast()
    {
        return Hours.Select(h => h.ToForecast(SiteId)).ToList();
    }
    public bool IsSameAs(WeatherUpdatePayload other)
    {
        return SiteId == other.SiteId && Hours.OrderBy(h => h.Start).SequenceEqual(other.Hours.OrderBy(h => h.Start));
    }
}