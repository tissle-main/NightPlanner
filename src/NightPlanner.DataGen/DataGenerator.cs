using NightPlanner.DataGen.Internal;
using NightPlanner.Domain.Plans;

namespace NightPlanner.DataGen;

public static class DataGenerator
{
    public static DataSet Generate(GenerationOptions options)
    {
        ScaleProfile profile = ScaleProfile.For(options.Scale);
        Catalog catalog = CatalogGenerator.Generate(profile, options.Seed);
        NightSchedule nights = NightGenerator.Generate(profile, catalog, options);
        WeatherGenerator.Generate(nights, options.Seed);
        VisibilityGenerator.Generate(nights, catalog, options.Seed);
        List<Slot> slots = SlotGenerator.Generate(catalog, nights, options.Seed);
        Workload workload = WorkloadGenerator.Generate(profile, catalog, nights, slots, options);
        (List<NightPlan> plans, List<PlanVersion> versions) = PlanGenerator.Generate(nights, slots, workload, options.Seed);
        SeriesSet series = SeriesGenerator.Generate(profile, catalog, workload.Blocks.Count, options);
        return new DataSet(
            Sites: catalog.Sites,
            Telescopes: catalog.Telescopes,
            Instruments: catalog.Instruments,
            Targets: catalog.Targets,
            Programs: workload.Programs,
            Nights: nights.Nights.Select(n => n.Night).ToList(),
            VisibilityWindows: nights.Nights.SelectMany(n => n.Windows).ToList(),
            WeatherForecastHours: nights.Nights.SelectMany(n => n.Weather).ToList(),
            MoonHours: MoonGenerator.Generate(nights, catalog),
            MaintenanceWindows: MaintenanceGenerator.Generate(profile, catalog, nights, slots, options.Seed),
            Series: series.Series,
            ObservationBlocks: workload.Blocks.Concat(series.Instances).ToList(),
            Plans: plans,
            PlanVersions: versions
        );
    }
}