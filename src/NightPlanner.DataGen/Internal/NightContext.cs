using NightPlanner.Domain.Nights;
using NightPlanner.Domain.Targets;
using NightPlanner.Domain.Weather;

namespace NightPlanner.DataGen.Internal;

internal sealed record NightContext(int SiteIndex, int Index, Night Night, PlanStage Stage, DateTimeOffset PublishedAt)
{
    public List<VisibilityWindow> Windows { get; } = [];
    public List<WeatherForecastHour> Weather { get; } = [];
    public int Minutes
    {
        get => Night.Interval.DurationMinutes;
    }
}