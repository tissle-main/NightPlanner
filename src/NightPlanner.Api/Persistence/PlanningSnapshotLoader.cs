using Microsoft.EntityFrameworkCore;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Programs;
using NightPlanner.Domain.Sites;
using NightPlanner.Domain.Targets;
using NightPlanner.Domain.Weather;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Api.Persistence;

internal sealed class PlanningSnapshotLoader(AppDbContext thisDb)
{
    #region Static
    private static List<string> CapabilitiesOf(IEnumerable<PlanningTelescope> telescopes)
    {
        //Only drops blocks that no installed instrument can take; whether one instrument covers everything is decided by rule I5.
        return telescopes.SelectMany(t => t.InstalledInstruments).SelectMany(i => i.Capabilities).Distinct().ToList();
    }
    #endregion

    #region Instance
    private async Task<List<PlanningTelescope>> LoadTelescopesAsync(Night night, CancellationToken cancellationToken)
    {
        int[] instrumentIds = night.Installations.Select(i => i.InstrumentId).ToArray();
        IQueryable<PlanningInstrument> installed = thisDb.Instruments.Where(i => instrumentIds.Contains(i.Id)).Select(
            i => new PlanningInstrument(i.Id, i.Capabilities)
        );
        Dictionary<int, PlanningInstrument> instruments = await installed.ToDictionaryAsync(i => i.Id, cancellationToken);
        IQueryable<Telescope> onSite = thisDb.Telescopes.AsNoTracking().Where(t => t.SiteId == night.SiteId).OrderBy(t => t.Id);
        List<Telescope> telescopes = await onSite.ToListAsync(cancellationToken);
        return telescopes.Select(
            t => new PlanningTelescope(t.Id, t.ChangeOverMinutes, t.SlewRateDegPerMin, t.SettleMinutes, InstalledOn(t.Id))
        ).ToList();

        List<PlanningInstrument> InstalledOn(int telescopeId)
        {
            return night.Installations.Where(i => i.TelescopeId == telescopeId).Select(i => instruments[i.InstrumentId]).ToList();
        }
    }
    private async Task<ILookup<int, PlanningDependency>> LoadDependenciesAsync(
        IQueryable<ObservationBlock> blocks,
        CancellationToken cancellationToken
    )
    {
        var edges = blocks.SelectMany(
            collectionSelector: o => o.Dependencies,
            resultSelector: static (o, d) => new { o.Id, d.PredecessorId, d.LagMinutes }
        );
        var withPredecessors = edges.Join(
            inner: thisDb.ObservationBlocks,
            outerKeySelector: e => e.PredecessorId,
            innerKeySelector: p => p.Id,
            resultSelector: static (e, p) => new { e.Id, e.PredecessorId, e.LagMinutes, p.CompletedAt }
        );
        var loaded = await withPredecessors.OrderBy(e => e.Id).ThenBy(e => e.PredecessorId).ToListAsync(cancellationToken);
        return loaded.ToLookup(e => e.Id, e => new PlanningDependency(e.PredecessorId, e.LagMinutes, e.CompletedAt));
    }
    private async Task<List<PlanningBlock>> LoadBlocksAsync(
        IQueryable<ObservationBlock> blocks,
        Site site,
        CancellationToken cancellationToken
    )
    {
        ILookup<int, PlanningDependency> dependencies = await LoadDependenciesAsync(blocks, cancellationToken);
        var projection = blocks.OrderBy(o => o.Id).Select(o => new
        {
            o.Id,
            o.ProgramId,
            o.TargetId,
            o.DurationMinutes,
            o.RequiredCapabilities,
            o.MaxCloudCover,
            o.MaxSeeing,
            o.EarliestStart,
            o.LatestStart,
            o.SubmittedAt,
            o.Status,
        });
        var loaded = await projection.ToListAsync(cancellationToken);
        return loaded.Select(
            o => new PlanningBlock(
                Id: o.Id,
                ProgramId: o.ProgramId,
                TargetId: o.TargetId,
                DurationMinutes: o.DurationMinutes,
                RequiredCapabilities: o.RequiredCapabilities,
                MaxCloudCover: o.MaxCloudCover,
                MaxSeeing: o.MaxSeeing,
                EarliestStart: o.EarliestStart,
                LatestStart: o.LatestStart,
                SubmittedOn: Night.DateOf(site, o.SubmittedAt),
                Status: o.Status,
                Dependencies: dependencies[o.Id].ToList()
            )
        ).ToList();
    }
    private async Task<PlanningSnapshot> LoadAsync(
        Site site,
        Night night,
        List<PlanningTelescope> telescopes,
        IQueryable<ObservationBlock> source,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        List<PlanningBlock> blocks = await LoadBlocksAsync(source, site, cancellationToken);

        int[] programIds = blocks.Select(b => b.ProgramId).OfType<int>().Distinct().ToArray();
        IQueryable<ScienceProgram> programs = thisDb.Programs.AsNoTracking().Where(p => programIds.Contains(p.Id));
        List<ScienceProgram> loadedPrograms = await programs.ToListAsync(cancellationToken);
        int[] targetIds = blocks.Select(b => b.TargetId).Distinct().ToArray();
        IQueryable<PlanningTarget> targets = thisDb.Targets.Where(t => targetIds.Contains(t.Id)).Select(
            t => new PlanningTarget(t.Id, t.RightAscensionDeg, t.DeclinationDeg)
        );
        IQueryable<VisibilityWindow> windows = thisDb.VisibilityWindows.AsNoTracking().Where(w => w.NightId == night.Id);

        //Forecast intervals last an hour, so the one that covers the start of the night begins less than an hour before it.
        DateTimeOffset forecastFrom = night.Start.AddHours(-1);
        IQueryable<WeatherForecastHour> weather = thisDb.WeatherForecastHours.AsNoTracking().Where(
            w => w.SiteId == site.Id && w.Start > forecastFrom && w.Start < night.End
        );
        return new PlanningSnapshot(
            NightDate: night.Date,
            Night: night.Interval,
            Now: now,
            Telescopes: telescopes,
            Targets: await targets.ToListAsync(cancellationToken),
            Weather: await weather.ToListAsync(cancellationToken),
            VisibilityWindows: await windows.ToListAsync(cancellationToken),
            Programs: loadedPrograms.Select(p => new PlanningProgram(p.Id, p.Category, p.RemainingMinutes)).ToList(),
            Blocks: blocks
        );
    }
    public async Task<PlanningSnapshot> LoadCandidatesAsync(Site site, Night night, DateTimeOffset now, CancellationToken cancellationToken)
    {
        List<PlanningTelescope> telescopes = await LoadTelescopesAsync(night, cancellationToken);

        List<string> available = CapabilitiesOf(telescopes);
        IQueryable<ObservationBlock> candidates = thisDb.ObservationBlocks.AsNoTracking().Where(
            o => o.Status == ObservationBlockStatus.Pending && o.ProgramId != null && o.RequiredCapabilities.All(c => available.Contains(c))
        );
        return await LoadAsync(site, night, telescopes, candidates, now, cancellationToken);
    }
    public async Task<PlanningSnapshot> LoadBlocksAsync(
        Site site,
        Night night,
        int[] blockIds,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        List<PlanningTelescope> telescopes = await LoadTelescopesAsync(night, cancellationToken);
        IQueryable<ObservationBlock> named = thisDb.ObservationBlocks.AsNoTracking().Where(o => blockIds.Contains(o.Id));
        return await LoadAsync(site, night, telescopes, named, now, cancellationToken);
    }
    public async Task<PlanningSnapshot> LoadReplanningAsync(
        Site site,
        Night night,
        IReadOnlyCollection<int> plannedIds,
        IReadOnlyCollection<int> removedIds,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        //The blocks of the plan and everything that can fill its free time. Of the targets of opportunity only the just removed ones:
        //the others belong to other sites or were given up before.
        List<PlanningTelescope> telescopes = await LoadTelescopesAsync(night, cancellationToken);
        List<string> available = CapabilitiesOf(telescopes);
        IQueryable<ObservationBlock> source = thisDb.ObservationBlocks.AsNoTracking().Where(
            o => plannedIds.Contains(o.Id)
                || (o.Status == ObservationBlockStatus.Pending
                    && (o.ProgramId != null || removedIds.Contains(o.Id))
                    && o.RequiredCapabilities.All(c => available.Contains(c)))
        );

        return await LoadAsync(site, night, telescopes, source, now, cancellationToken);
    }
    #endregion
}