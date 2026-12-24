using NightPlanner.Domain.Common;
using NightPlanner.Domain.Targets;
using NightPlanner.Domain.Weather;

namespace NightPlanner.Planning.Snapshots;

public sealed record PlanningSnapshot(
    DateOnly NightDate,
    TimeInterval Night,
    DateTimeOffset Now,
    IReadOnlyList<PlanningTelescope> Telescopes,
    IReadOnlyList<PlanningTarget> Targets,
    IReadOnlyList<WeatherForecastHour> Weather,
    IReadOnlyList<VisibilityWindow> VisibilityWindows,
    IReadOnlyList<PlanningProgram> Programs,
    IReadOnlyList<PlanningBlock> Blocks
);