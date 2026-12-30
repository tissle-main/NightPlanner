using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Series;
using NightPlanner.Domain.Sites;

namespace NightPlanner.DataGen.Internal;

/// <summary>Generates series of repeated observations.</summary>
internal static class SeriesGenerator
{
    /// <summary>Number of nights after the published ones over which the starts of the series are spread.</summary>
    private const int StartNights = 10;

    /// <summary>Creates one instance with a known identifier.</summary>
    /// <param name="series">Series of the instance.</param>
    /// <param name="index">Zero-based position of the instance in the series.</param>
    /// <param name="id">Identifier of the new block.</param>
    /// <param name="template">Common properties of the instances.</param>
    /// <param name="submittedAt">Moment of submission.</param>
    /// <returns>The new block.</returns>
    private static ObservationBlock CreateInstance(CadenceSeries series, int index, int id, SeriesTemplate template, DateTimeOffset submittedAt)
    {
        ObservationBlock instance = new(
            programId: series.ProgramId,
            targetId: template.TargetId,
            durationMinutes: template.DurationMinutes,
            requiredCapabilities: template.RequiredCapabilities,
            maxCloudCover: template.MaxCloudCover,
            maxSeeing: template.MaxSeeing,
            earliestStart: null,
            latestStart: null,
            submittedAt: submittedAt
        )
        {
            Id = id,
        };
        instance.JoinSeries(series.Id, index, series.NightsOf(index));
        return instance;
    }

    /// <summary>Creates a series with a random period, tolerance and start.</summary>
    /// <param name="profile">Amounts of data to generate.</param>
    /// <param name="id">Identifier of the new series.</param>
    /// <param name="options">Options of the generated data.</param>
    /// <param name="random">Source of random values.</param>
    /// <returns>The new series.</returns>
    private static CadenceSeries CreateSeries(ScaleProfile profile, int id, GenerationOptions options, DataRandom random)
    {
        int period = random.Between(3, 7);
        int tolerance = random.Between(0, (period - 1) / 2);

        //The published nights have hardly any free time, so most of the series begin where the plans are still to be built.
        int firstNight = random.Between(1, profile.PublishedPlanNights + StartNights);
        return new CadenceSeries(
            programId: random.Between(1, profile.Programs),
            instanceCount: random.Between(3, 8),
            periodNights: period,
            toleranceNights: tolerance,
            anchorNight: options.Date.AddDays(tolerance + firstNight)
        )
        {
            Id = id,
        };
    }

    /// <summary>Creates the common properties of the instances.</summary>
    /// <param name="catalog">Generated sites, telescopes, instruments and targets.</param>
    /// <param name="random">Source of random values.</param>
    /// <returns>The common properties of the instances.</returns>
    private static SeriesTemplate CreateTemplate(Catalog catalog, DataRandom random)
    {
        Instrument instrument = random.Pick(catalog.Instruments);
        return new SeriesTemplate(
            TargetId: random.Between(catalog.NeverVisible.Count + catalog.ShortVisible.Count + 1, catalog.Targets.Count),
            DurationMinutes: 5 * random.Between(4, 18),
            RequiredCapabilities: [instrument.Capabilities[0]],
            MaxCloudCover: random.Between(50, 90),
            MaxSeeing: random.Between(150, 250) / 100m
        );
    }

    /// <summary>Generates all the series with their instances.</summary>
    /// <param name="profile">Amounts of data to generate.</param>
    /// <param name="catalog">Generated sites, telescopes, instruments and targets.</param>
    /// <param name="blocks">Number of blocks that already have identifiers.</param>
    /// <param name="options">Options of the generated data.</param>
    /// <returns>The series and their instances.</returns>
    public static SeriesSet Generate(ScaleProfile profile, Catalog catalog, int blocks, GenerationOptions options)
    {
        //A stream of its own, so that the series do not change the rest of the data.
        DataRandom random = new(options.Seed, "series");
        List<CadenceSeries> all = [];
        List<ObservationBlock> instances = [];
        for(int i = 1; i <= profile.Series; i++)
        {
            CadenceSeries series = CreateSeries(profile, i, options, random);
            SeriesTemplate template = CreateTemplate(catalog, random);
            all.Add(series);
            for(int index = 0; index < series.InstanceCount; index++)
            {
                instances.Add(CreateInstance(series, index, blocks + instances.Count + 1, template, options.Now.AddDays(-1)));
            }
        }
        return new SeriesSet(all, instances);
    }
}