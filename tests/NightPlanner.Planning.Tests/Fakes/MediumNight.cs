using NightPlanner.DataGen;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Sites;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Tests.Fakes;

internal static class MediumNight
{
    private static readonly Lazy<DataSet> Data = new(static DataSet() =>
    {
        return DataGenerator.Generate(new GenerationOptions(DataScale.Medium, GenerationOptions.DefaultSeed, GenerationOptions.DefaultDate));
    });

    public static PlanningSnapshot Snapshot(int siteId, int nightsAhead)
    {
        DataSet data = Data.Value;
        Site site = data.Sites.Single(s => s.Id == siteId);
        Night night = data.Nights.Single(n => n.SiteId == siteId && n.Date == GenerationOptions.DefaultDate.AddDays(nightsAhead));
        Dictionary<int, Instrument> instruments = data.Instruments.ToDictionary(i => i.Id);
        Dictionary<int, ObservationBlock> blocks = data.ObservationBlocks.ToDictionary(b => b.Id);
        return new PlanningSnapshot(
            NightDate: night.Date,
            Night: night.Interval,
            Now: new DateTimeOffset(GenerationOptions.DefaultDate, TimeOnly.MinValue, TimeSpan.Zero),
            Telescopes: data.Telescopes.Where(t => t.SiteId == siteId).Select(ToTelescope).ToList(),
            Targets: data.Targets.Select(t => new PlanningTarget(t.Id, t.RightAscensionDeg, t.DeclinationDeg)).ToList(),
            Weather: data.WeatherForecastHours.Where(w => w.SiteId == siteId && w.Interval.Overlaps(night.Interval)).ToList(),
            VisibilityWindows: data.VisibilityWindows.Where(w => w.NightId == night.Id).ToList(),
            Programs: data.Programs.Select(p => new PlanningProgram(p.Id, p.Category, p.RemainingMinutes)).ToList(),
            Blocks: data.ObservationBlocks.Where(b => b.Status == ObservationBlockStatus.Pending).Select(ToBlock).ToList()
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

        PlanningBlock ToBlock(ObservationBlock block)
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
                    d => new PlanningDependency(d.PredecessorId, d.LagMinutes, blocks[d.PredecessorId].CompletedAt)
                ).ToList()
            );
        }
    }
}