using NightPlanner.Domain.Moon;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Programs;
using NightPlanner.Domain.Series;
using NightPlanner.Domain.Sites;
using NightPlanner.Domain.Targets;
using NightPlanner.Domain.Weather;

namespace NightPlanner.DataGen;

/// <summary>Complete set of generated data, ready to be stored.</summary>
/// <param name="Sites">Sites.</param>
/// <param name="Telescopes">Telescopes of all the sites.</param>
/// <param name="Instruments">Instruments of all the sites.</param>
/// <param name="Targets">Targets.</param>
/// <param name="Programs">Science programs.</param>
/// <param name="Nights">Nights with the installed instruments.</param>
/// <param name="VisibilityWindows">Visibility of the targets.</param>
/// <param name="WeatherForecastHours">Weather forecast by hour.</param>
/// <param name="MoonHours">Data about the Moon by hour.</param>
/// <param name="MaintenanceWindows">Maintenance windows of the telescopes.</param>
/// <param name="Series">Series of repeated observations.</param>
/// <param name="ObservationBlocks">Blocks, including the instances of the series.</param>
/// <param name="Plans">Published and closed plans.</param>
/// <param name="PlanVersions">Versions of these plans.</param>
public sealed record DataSet(
    IReadOnlyList<Site> Sites,
    IReadOnlyList<Telescope> Telescopes,
    IReadOnlyList<Instrument> Instruments,
    IReadOnlyList<Target> Targets,
    IReadOnlyList<ScienceProgram> Programs,
    IReadOnlyList<Night> Nights,
    IReadOnlyList<VisibilityWindow> VisibilityWindows,
    IReadOnlyList<WeatherForecastHour> WeatherForecastHours,
    IReadOnlyList<MoonHour> MoonHours,
    IReadOnlyList<MaintenanceWindow> MaintenanceWindows,
    IReadOnlyList<CadenceSeries> Series,
    IReadOnlyList<ObservationBlock> ObservationBlocks,
    IReadOnlyList<NightPlan> Plans,
    IReadOnlyList<PlanVersion> PlanVersions
);