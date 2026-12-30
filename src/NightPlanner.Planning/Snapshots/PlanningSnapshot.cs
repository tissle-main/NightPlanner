using NightPlanner.Domain.Common;
using NightPlanner.Domain.Moon;
using NightPlanner.Domain.Sites;
using NightPlanner.Domain.Targets;
using NightPlanner.Domain.Weather;

namespace NightPlanner.Planning.Snapshots;

/// <summary>All the data needed to plan one night of one site, loaded once and never changed.</summary>
/// <param name="NightDate">Date of the night.</param>
/// <param name="Night">Time of the night.</param>
/// <param name="Now">Current moment, before which nothing can be planned.</param>
/// <param name="Telescopes">Telescopes with their installed instruments.</param>
/// <param name="Targets">Targets of the blocks.</param>
/// <param name="Weather">Weather forecast.</param>
/// <param name="Moon">Data about the Moon.</param>
/// <param name="MaintenanceWindows">Maintenance windows of the telescopes.</param>
/// <param name="VisibilityWindows">Visibility of the targets.</param>
/// <param name="Programs">Programs of the blocks.</param>
/// <param name="Blocks">Blocks to plan or to check.</param>
public sealed record PlanningSnapshot(
    DateOnly NightDate,
    TimeInterval Night,
    DateTimeOffset Now,
    IReadOnlyList<PlanningTelescope> Telescopes,
    IReadOnlyList<PlanningTarget> Targets,
    IReadOnlyList<WeatherForecastHour> Weather,
    IReadOnlyList<MoonHour> Moon,
    IReadOnlyList<MaintenanceWindow> MaintenanceWindows,
    IReadOnlyList<VisibilityWindow> VisibilityWindows,
    IReadOnlyList<PlanningProgram> Programs,
    IReadOnlyList<PlanningBlock> Blocks
);