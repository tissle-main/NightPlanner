using NightPlanner.Domain.Nights;
using NightPlanner.Domain.Targets;
using NightPlanner.Domain.Weather;

namespace NightPlanner.DataGen.Internal;

/// <summary>Night together with everything generated for it.</summary>
/// <param name="SiteIndex">Zero-based index of the site.</param>
/// <param name="Index">Zero-based number of the night at its site.</param>
/// <param name="Night">Night.</param>
/// <param name="Stage">What happens with the plan of the night.</param>
/// <param name="PublishedAt">Moment when its plan is published.</param>
internal sealed record NightContext(int SiteIndex, int Index, Night Night, PlanStage Stage, DateTimeOffset PublishedAt)
{
    /// <summary>Visibility windows of the night.</summary>
    public List<VisibilityWindow> Windows { get; } = [];

    /// <summary>Weather forecast of the night.</summary>
    public List<WeatherForecastHour> Weather { get; } = [];

    /// <summary>Length of the night, in minutes.</summary>
    public int Minutes
    {
        get => Night.Interval.DurationMinutes;
    }
}