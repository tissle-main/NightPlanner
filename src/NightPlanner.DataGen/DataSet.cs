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