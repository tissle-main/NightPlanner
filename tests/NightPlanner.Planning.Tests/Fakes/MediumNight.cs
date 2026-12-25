using NightPlanner.DataGen;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Sites;
using NightPlanner.Planning.Configuration;
using NightPlanner.Planning.Consortium;
using NightPlanner.Planning.Forecasting;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.Strategies;

namespace NightPlanner.Planning.Tests.Fakes;

internal static class MediumNight
{
    private static readonly Lazy<DataSet> Data = new(static DataSet() =>
    {
        return DataGenerator.Generate(new GenerationOptions(DataScale.Medium, GenerationOptions.DefaultSeed, GenerationOptions.DefaultDate));
    });
    private static readonly Lazy<Dictionary<int, DateTimeOffset?>> CompletedAt = new(static Dictionary<int, DateTimeOffset?>() =>
    {
        return Data.Value.ObservationBlocks.ToDictionary(b => b.Id, b => b.CompletedAt);
    });

    private static PlanningBlock ToBlock(Site site, ObservationBlock block)
    {
        return new PlanningBlock(
            Id: block.Id,
            ProgramId: block.ProgramId,
            TargetId: block.TargetId,
            DurationMinutes: block.DurationMinutes,
            RequiredCapabilities: block.RequiredCapabilities,
            MaxCloudCover: block.MaxCloudCover,
            MaxSeeing: block.MaxSeeing,
            EarliestStart: block.EarliestStart,
            LatestStart: block.LatestStart,
            SubmittedOn: Night.DateOf(site, block.SubmittedAt),
            Status: block.Status,
            Dependencies: block.Dependencies.Select(
                d => new PlanningDependency(d.PredecessorId, d.LagMinutes, CompletedAt.Value[d.PredecessorId])
            ).ToList()
        )
        {
            SeriesId = block.SeriesId,
            Nights = block.FirstNight is null ? null : new NightRange(block.FirstNight!.Value, block.LastNight!.Value),
            MaxMoonIllumination = block.MaxMoonIllumination,
            MinMoonDistanceDeg = block.MinMoonDistanceDeg,
        };
    }
    private static PlanningSnapshot Create(Night night, IReadOnlyList<PlanningBlock> blocks)
    {
        DataSet data = Data.Value;
        Dictionary<int, Instrument> instruments = data.Instruments.ToDictionary(i => i.Id);
        return new PlanningSnapshot(
            NightDate: night.Date,
            Night: night.Interval,
            Now: new DateTimeOffset(GenerationOptions.DefaultDate, TimeOnly.MinValue, TimeSpan.Zero),
            Telescopes: data.Telescopes.Where(t => t.SiteId == night.SiteId).Select(ToTelescope).ToList(),
            Targets: data.Targets.Select(t => new PlanningTarget(t.Id, t.RightAscensionDeg, t.DeclinationDeg)).ToList(),
            Weather: data.WeatherForecastHours.Where(w => w.SiteId == night.SiteId && w.Interval.Overlaps(night.Interval)).ToList(),
            Moon: data.MoonHours.Where(m => m.SiteId == night.SiteId && m.Start < night.End && night.Start < m.Start.AddHours(1)).ToList(),
            MaintenanceWindows: data.MaintenanceWindows.Where(w => w.Interval.Overlaps(night.Interval)).ToList(),
            VisibilityWindows: data.VisibilityWindows.Where(w => w.NightId == night.Id).ToList(),
            Programs: data.Programs.Select(p => new PlanningProgram(p.Id, p.Category, p.RemainingMinutes)).ToList(),
            Blocks: blocks
        );

        PlanningTelescope ToTelescope(Telescope telescope)
        {
            IEnumerable<InstrumentInstallation> installed = night.Installations.Where(i => i.TelescopeId == telescope.Id);
            return new PlanningTelescope(
                Id: telescope.Id,
                ChangeOverMinutes: telescope.ChangeOverMinutes,
                SlewRateDegPerMin: telescope.SlewRateDegPerMin,
                SettleMinutes: telescope.SettleMinutes,
                InstalledInstruments: installed.Select(i => new PlanningInstrument(i.InstrumentId, instruments[i.InstrumentId].Capabilities)).ToList()
            );
        }
    }
    public static PlanningSnapshot Snapshot(int siteId, int nightsAhead)
    {
        //Without the instances of series, which take part in a forecast only: the comparisons of ALGORITHMS.md are for the other blocks.
        DataSet data = Data.Value;
        Site site = data.Sites.Single(s => s.Id == siteId);
        Night night = data.Nights.Single(n => n.SiteId == siteId && n.Date == GenerationOptions.DefaultDate.AddDays(nightsAhead));
        IEnumerable<ObservationBlock> pending = data.ObservationBlocks.Where(b => b.Status == ObservationBlockStatus.Pending && b.SeriesId is null);
        return Create(night, pending.Select(b => ToBlock(site, b)).ToList());
    }
    public static IReadOnlyList<SiteSnapshot> Consortium(int nightsAhead)
    {
        return Data.Value.Sites.Select(s => new SiteSnapshot(s.Id, Snapshot(s.Id, nightsAhead))).ToList();
    }
    public static (IReadOnlyList<TelescopePorts> Telescopes, IReadOnlyList<PlanningSnapshot> Sites) PossibleConfigurations(int nightsAhead)
    {
        DataSet data = Data.Value;
        return (data.Telescopes.Select(t => new TelescopePorts(t.Id, t.Ports)).ToList(), Consortium(nightsAhead).Select(ToPossible).ToList());

        PlanningSnapshot ToPossible(SiteSnapshot site)
        {
            return site.Snapshot with
            {
                Telescopes = site.Snapshot.Telescopes.Select(WithCompatible).ToList(),
            };
        }

        PlanningTelescope WithCompatible(PlanningTelescope telescope)
        {
            IEnumerable<Instrument> compatible = data.Instruments.Where(i => i.IsCompatibleWith(telescope.Id));
            return telescope with
            {
                InstalledInstruments = compatible.Select(i => new PlanningInstrument(i.Id, i.Capabilities)).ToList(),
            };
        }
    }
    public static ForecastInput Horizon(int firstNight, int nights, bool fairness, string strategy = PlanningStrategies.Default)
    {
        DataSet data = Data.Value;
        DateOnly from = GenerationOptions.DefaultDate.AddDays(firstNight);
        DateOnly to = from.AddDays(nights - 1);
        List<Night> horizon = data.Nights.Where(n => n.Date >= from && n.Date <= to).ToList();
        HashSet<int> nightIds = horizon.Select(n => n.Id).ToHashSet();
        IEnumerable<NightPlan> plans = data.Plans.Where(p => p.Status == NightPlanStatus.Published && nightIds.Contains(p.NightId));
        Dictionary<int, List<DraftAssignment>> published = plans.ToDictionary(p => p.NightId, ToDrafts);
        HashSet<int> publishedIds = published.Values.SelectMany(p => p).Select(a => a.BlockId).ToHashSet();
        List<ObservationBlock> considered = data.ObservationBlocks.Where(
            b => b.Status == ObservationBlockStatus.Pending || publishedIds.Contains(b.Id)
        ).ToList();
        Dictionary<int, List<PlanningBlock>> blocks = data.Sites.ToDictionary(s => s.Id, s => considered.Select(b => ToBlock(s, b)).ToList());
        return new ForecastInput(
            From: from,
            To: to,
            Now: new DateTimeOffset(GenerationOptions.DefaultDate, TimeOnly.MinValue, TimeSpan.Zero),
            Fairness: fairness,
            Strategy: strategy,
            Nights: horizon.Select(
                n => new ForecastNight(n.SiteId, Create(n, blocks[n.SiteId]), published.GetValueOrDefault(n.Id))
            ).ToList(),
            Programs: data.Programs.Select(p => new ForecastProgram(p.Id, p.AllocatedMinutes)).ToList(),
            Series: data.Series.Select(s => new ForecastSeries(s.Id, s.InstanceCount, MissedCount: 0)).ToList()
        );

        static List<DraftAssignment> ToDrafts(NightPlan plan)
        {
            return plan.Assignments.Select(
                a => new DraftAssignment(a.ObservationBlockId, a.TelescopeId, a.InstrumentId, a.Start, a.End)
            ).ToList();
        }
    }
}