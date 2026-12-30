using Microsoft.EntityFrameworkCore;
using NightPlanner.Domain.Moon;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Programs;
using NightPlanner.Domain.Sites;
using NightPlanner.Domain.Targets;
using NightPlanner.Domain.Weather;
using NightPlanner.Planning;
using NightPlanner.Planning.Consortium;
using NightPlanner.Planning.Forecasting;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Api.Persistence;

/// <summary>Loads the data for planning from the database.</summary>
/// <param name="thisDb">Database of the application.</param>
/// <remarks>Consistency between the queries is up to the caller, who opens the transaction.</remarks>
internal sealed class PlanningSnapshotLoader(AppDbContext thisDb)
{
    #region Static
    /// <summary>Used when published plans do not matter.</summary>
    private static readonly Dictionary<int, IReadOnlyList<DraftAssignment>> NoPlans = [];

    /// <summary>Returns the snapshots of the nights by site.</summary>
    /// <param name="nights">Nights to load the data for.</param>
    /// <returns>The snapshots of the nights by site.</returns>
    private static List<SiteSnapshot> ToSites(IEnumerable<ForecastNight> nights)
    {
        return nights.Select(n => new SiteSnapshot(n.SiteId, n.Snapshot)).ToList();
    }

    /// <summary>Returns all the capabilities of the installed instruments.</summary>
    /// <param name="telescopes">Telescopes with their installed instruments.</param>
    /// <returns>All the capabilities of the installed instruments.</returns>
    private static List<string> CapabilitiesOf(IEnumerable<PlanningTelescope> telescopes)
    {
        //Only drops blocks that no installed instrument can take; whether one instrument covers everything is decided by the planning rules.
        return telescopes.SelectMany(t => t.InstalledInstruments).SelectMany(i => i.Capabilities).Distinct().ToList();
    }

    /// <summary>Converts a telescope with its instruments.</summary>
    /// <param name="telescope">Telescope to convert.</param>
    /// <param name="instruments">Instruments installed on the telescope.</param>
    /// <returns>The converted object.</returns>
    private static PlanningTelescope ToPlanning(Telescope telescope, IReadOnlyList<PlanningInstrument> instruments)
    {
        return new PlanningTelescope(
            Id: telescope.Id,
            ChangeOverMinutes: telescope.ChangeOverMinutes,
            SlewRateDegPerMin: telescope.SlewRateDegPerMin,
            SettleMinutes: telescope.SettleMinutes,
            InstalledInstruments: instruments
        );
    }

    /// <summary>Returns the moment after which the needed hourly data starts.</summary>
    /// <param name="night">Night with its installed instruments.</param>
    /// <returns>The moment after which the needed hourly data starts.</returns>
    private static DateTimeOffset FirstForecastAfter(Night night)
    {
        //Forecast intervals last an hour, so the one that covers the start of the night begins less than an hour before it.
        return night.Start.AddHours(-1);
    }
    #endregion

    #region Instance
    /// <summary>Loads the telescopes with the installed instruments by night.</summary>
    /// <param name="nights">Nights to load the data for.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The telescopes with their installed instruments by night.</returns>
    private async Task<Dictionary<int, List<PlanningTelescope>>> LoadTelescopesAsync(
        IReadOnlyList<Night> nights,
        CancellationToken cancellationToken
    )
    {
        int[] instrumentIds = nights.SelectMany(n => n.Installations).Select(i => i.InstrumentId).Distinct().ToArray();
        IQueryable<PlanningInstrument> installed = thisDb.Instruments.Where(i => instrumentIds.Contains(i.Id)).Select(
            i => new PlanningInstrument(i.Id, i.Capabilities)
        );
        Dictionary<int, PlanningInstrument> instruments = await installed.ToDictionaryAsync(i => i.Id, cancellationToken);
        int[] siteIds = nights.Select(n => n.SiteId).Distinct().ToArray();
        IQueryable<Telescope> onSites = thisDb.Telescopes.AsNoTracking().Where(t => siteIds.Contains(t.SiteId)).OrderBy(t => t.Id);
        ILookup<int, Telescope> telescopes = (await onSites.ToListAsync(cancellationToken)).ToLookup(t => t.SiteId);
        return nights.ToDictionary(n => n.Id, ToTelescopes);

        List<PlanningTelescope> ToTelescopes(Night night)
        {
            return telescopes[night.SiteId].Select(t => ToPlanning(t, InstalledOn(night, t.Id))).ToList();
        }

        List<PlanningInstrument> InstalledOn(Night night, int telescopeId)
        {
            return night.Installations.Where(i => i.TelescopeId == telescopeId).Select(i => instruments[i.InstrumentId]).ToList();
        }
    }

    /// <summary>Loads the telescopes with the installed instruments of one night.</summary>
    /// <param name="night">Night with its installed instruments.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The telescopes with their installed instruments.</returns>
    private async Task<List<PlanningTelescope>> LoadTelescopesAsync(Night night, CancellationToken cancellationToken)
    {
        Dictionary<int, List<PlanningTelescope>> telescopes = await LoadTelescopesAsync([night], cancellationToken);
        return telescopes[night.Id];
    }

    /// <summary>Loads the dependencies of the blocks by block.</summary>
    /// <param name="blocks">Query of the blocks to load.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The dependencies by dependent block.</returns>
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

    /// <summary>Loads the blocks by site, because the date of submission depends on the time zone of the site.</summary>
    /// <param name="blocks">Query of the blocks to load.</param>
    /// <param name="sites">Sites whose time zones are used.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The blocks by site.</returns>
    private async Task<Dictionary<int, List<PlanningBlock>>> LoadBlocksAsync(
        IQueryable<ObservationBlock> blocks,
        IReadOnlyList<Site> sites,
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
            o.SeriesId,
            o.FirstNight,
            o.LastNight,
            o.MaxMoonIllumination,
            o.MinMoonDistanceDeg,
        });
        var loaded = await projection.ToListAsync(cancellationToken);
        Dictionary<int, List<PlanningDependency>> predecessors = loaded.ToDictionary(o => o.Id, o => dependencies[o.Id].ToList());
        return sites.ToDictionary(s => s.Id, ToBlocks);

        List<PlanningBlock> ToBlocks(Site site)
        {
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
                    Dependencies: predecessors[o.Id]
                )
                {
                    SeriesId = o.SeriesId,
                    Nights = ToNights(o.FirstNight, o.LastNight),
                    MaxMoonIllumination = o.MaxMoonIllumination,
                    MinMoonDistanceDeg = o.MinMoonDistanceDeg,
                }
            ).ToList();
        }

        static NightRange? ToNights(DateOnly? first, DateOnly? last)
        {
            if(first is not DateOnly from)
            {
                return null;
            }
            return last is DateOnly to ? new NightRange(from, to) : null;
        }
    }

    /// <summary>Loads the coordinates of the targets.</summary>
    /// <param name="targetIds">Identifiers of the targets.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The coordinates of the targets.</returns>
    private async Task<List<PlanningTarget>> LoadTargetsAsync(int[] targetIds, CancellationToken cancellationToken)
    {
        IQueryable<PlanningTarget> targets = thisDb.Targets.Where(t => targetIds.Contains(t.Id)).Select(
            t => new PlanningTarget(t.Id, t.RightAscensionDeg, t.DeclinationDeg)
        );
        return await targets.ToListAsync(cancellationToken);
    }

    /// <summary>Loads the data about the Moon by site.</summary>
    /// <param name="nights">Nights to load the data for.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The data about the Moon by site.</returns>
    private async Task<ILookup<int, MoonHour>> LoadMoonAsync(IReadOnlyList<Night> nights, CancellationToken cancellationToken)
    {
        int[] siteIds = nights.Select(n => n.SiteId).Distinct().ToArray();
        DateTimeOffset from = nights.Min(FirstForecastAfter);
        DateTimeOffset to = nights.Max(n => n.End);
        IQueryable<MoonHour> hours = thisDb.MoonHours.AsNoTracking().Where(m => siteIds.Contains(m.SiteId) && m.Start > from && m.Start < to);
        return (await hours.ToListAsync(cancellationToken)).ToLookup(m => m.SiteId);
    }

    /// <summary>Loads the maintenance windows by site.</summary>
    /// <param name="nights">Nights to load the data for.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The maintenance windows by site.</returns>
    private async Task<ILookup<int, MaintenanceWindow>> LoadMaintenanceAsync(IReadOnlyList<Night> nights, CancellationToken cancellationToken)
    {
        int[] siteIds = nights.Select(n => n.SiteId).Distinct().ToArray();
        DateTimeOffset from = nights.Min(n => n.Start);
        DateTimeOffset to = nights.Max(n => n.End);
        var windows = thisDb.MaintenanceWindows.AsNoTracking().Join(
            inner: thisDb.Telescopes.Where(t => siteIds.Contains(t.SiteId)),
            outerKeySelector: w => w.TelescopeId,
            innerKeySelector: t => t.Id,
            resultSelector: static (w, t) => new { t.SiteId, Window = w }
        );
        var loaded = await windows.Where(w => w.Window.Start < to && w.Window.End > from).ToListAsync(cancellationToken);
        return loaded.ToLookup(w => w.SiteId, w => w.Window);
    }

    /// <summary>Loads the snapshot of one night with the given blocks.</summary>
    /// <param name="site">Site of the night.</param>
    /// <param name="night">Night with its installed instruments.</param>
    /// <param name="telescopes">Telescopes with their installed instruments.</param>
    /// <param name="source">Query of the blocks to load.</param>
    /// <param name="now">Current time, UTC.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The planning data of the night.</returns>
    private async Task<PlanningSnapshot> LoadAsync(
        Site site,
        Night night,
        List<PlanningTelescope> telescopes,
        IQueryable<ObservationBlock> source,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        List<PlanningBlock> blocks = (await LoadBlocksAsync(source, [site], cancellationToken))[site.Id];

        int[] programIds = blocks.Select(b => b.ProgramId).OfType<int>().Distinct().ToArray();
        IQueryable<ScienceProgram> programs = thisDb.Programs.AsNoTracking().Where(p => programIds.Contains(p.Id));
        List<ScienceProgram> loadedPrograms = await programs.ToListAsync(cancellationToken);
        int[] targetIds = blocks.Select(b => b.TargetId).Distinct().ToArray();
        IQueryable<VisibilityWindow> windows = thisDb.VisibilityWindows.AsNoTracking().Where(w => w.NightId == night.Id);

        DateTimeOffset forecastFrom = FirstForecastAfter(night);
        IQueryable<WeatherForecastHour> weather = thisDb.WeatherForecastHours.AsNoTracking().Where(
            w => w.SiteId == site.Id && w.Start > forecastFrom && w.Start < night.End
        );
        ILookup<int, MoonHour> moon = await LoadMoonAsync([night], cancellationToken);
        ILookup<int, MaintenanceWindow> maintenance = await LoadMaintenanceAsync([night], cancellationToken);
        return new PlanningSnapshot(
            NightDate: night.Date,
            Night: night.Interval,
            Now: now,
            Telescopes: telescopes,
            Targets: await LoadTargetsAsync(targetIds, cancellationToken),
            Weather: await weather.ToListAsync(cancellationToken),
            Moon: moon[site.Id].ToList(),
            MaintenanceWindows: maintenance[site.Id].ToList(),
            VisibilityWindows: await windows.ToListAsync(cancellationToken),
            Programs: loadedPrograms.Select(p => new PlanningProgram(p.Id, p.Category, p.RemainingMinutes)).ToList(),
            Blocks: blocks
        );
    }

    /// <summary>Loads the snapshots of several nights at once.</summary>
    /// <param name="nights">Nights to load the data for.</param>
    /// <param name="telescopes">Telescopes with their installed instruments by night.</param>
    /// <param name="published">Assignments of the published plans by night.</param>
    /// <param name="now">Current time, UTC.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The planning data of each night with its published plan.</returns>
    private async Task<List<ForecastNight>> LoadNightsAsync(
        IReadOnlyList<Night> nights,
        Dictionary<int, List<PlanningTelescope>> telescopes,
        IReadOnlyDictionary<int, IReadOnlyList<DraftAssignment>> published,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        //Everything is read once for all the nights; the snapshots of the nights share what does not depend on the night.
        int[] nightIds = nights.Select(n => n.Id).ToArray();
        int[] siteIds = nights.Select(n => n.SiteId).Distinct().ToArray();
        int[] publishedIds = published.Values.SelectMany(p => p).Select(a => a.BlockId).ToArray();
        List<Site> sites = await thisDb.Sites.AsNoTracking().Where(s => siteIds.Contains(s.Id)).ToListAsync(cancellationToken);
        IQueryable<ObservationBlock> source = thisDb.ObservationBlocks.AsNoTracking().Where(
            o => (o.Status == ObservationBlockStatus.Pending && o.ProgramId != null) || publishedIds.Contains(o.Id)
        );
        Dictionary<int, List<PlanningBlock>> blocks = await LoadBlocksAsync(source, sites, cancellationToken);
        int[] targetIds = blocks[siteIds[0]].Select(b => b.TargetId).Distinct().ToArray();
        List<PlanningTarget> targets = await LoadTargetsAsync(targetIds, cancellationToken);
        List<ScienceProgram> programs = await thisDb.Programs.AsNoTracking().ToListAsync(cancellationToken);
        List<PlanningProgram> remaining = programs.Select(p => new PlanningProgram(p.Id, p.Category, p.RemainingMinutes)).ToList();

        IQueryable<VisibilityWindow> visible = thisDb.VisibilityWindows.AsNoTracking().Where(
            w => nightIds.Contains(w.NightId) && targetIds.Contains(w.TargetId)
        );
        ILookup<int, VisibilityWindow> windows = (await visible.ToListAsync(cancellationToken)).ToLookup(w => w.NightId);
        DateTimeOffset from = nights.Min(FirstForecastAfter);
        DateTimeOffset to = nights.Max(n => n.End);
        IQueryable<WeatherForecastHour> forecast = thisDb.WeatherForecastHours.AsNoTracking().Where(
            w => siteIds.Contains(w.SiteId) && w.Start > from && w.Start < to
        );
        ILookup<int, WeatherForecastHour> weather = (await forecast.ToListAsync(cancellationToken)).ToLookup(w => w.SiteId);
        ILookup<int, MoonHour> moon = await LoadMoonAsync(nights, cancellationToken);
        ILookup<int, MaintenanceWindow> maintenance = await LoadMaintenanceAsync(nights, cancellationToken);
        return nights.Select(ToForecastNight).ToList();

        ForecastNight ToForecastNight(Night night)
        {
            PlanningSnapshot snapshot = new(
                NightDate: night.Date,
                Night: night.Interval,
                Now: now,
                Telescopes: telescopes[night.Id],
                Targets: targets,
                Weather: weather[night.SiteId].Where(w => w.Start > FirstForecastAfter(night) && w.Start < night.End).ToList(),
                Moon: moon[night.SiteId].Where(m => m.Start > FirstForecastAfter(night) && m.Start < night.End).ToList(),
                MaintenanceWindows: maintenance[night.SiteId].Where(w => w.Interval.Overlaps(night.Interval)).ToList(),
                VisibilityWindows: windows[night.Id].ToList(),
                Programs: remaining,
                Blocks: blocks[night.SiteId]
            );
            return new ForecastNight(night.SiteId, snapshot, published.GetValueOrDefault(night.Id));
        }
    }

    /// <summary>Loads a night with all the waiting blocks that its instruments could observe.</summary>
    /// <param name="site">Site of the night.</param>
    /// <param name="night">Night with its installed instruments.</param>
    /// <param name="now">Current time, UTC.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The planning data of the night.</returns>
    public async Task<PlanningSnapshot> LoadCandidatesAsync(Site site, Night night, DateTimeOffset now, CancellationToken cancellationToken)
    {
        List<PlanningTelescope> telescopes = await LoadTelescopesAsync(night, cancellationToken);

        List<string> available = CapabilitiesOf(telescopes);
        IQueryable<ObservationBlock> candidates = thisDb.ObservationBlocks.AsNoTracking().Where(
            o => o.Status == ObservationBlockStatus.Pending && o.ProgramId != null && o.RequiredCapabilities.All(c => available.Contains(c))
        );
        return await LoadAsync(site, night, telescopes, candidates, now, cancellationToken);
    }

    /// <summary>Loads a night with only the named blocks.</summary>
    /// <param name="site">Site of the night.</param>
    /// <param name="night">Night with its installed instruments.</param>
    /// <param name="blockIds">Identifiers of the observation blocks.</param>
    /// <param name="now">Current time, UTC.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The planning data of the night.</returns>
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

    /// <summary>Loads a night with the blocks of its plan and those that can fill its free time.</summary>
    /// <param name="site">Site of the night.</param>
    /// <param name="night">Night with its installed instruments.</param>
    /// <param name="plannedIds">Identifiers of the blocks that are in the plan.</param>
    /// <param name="removedIds">Identifiers of the blocks that were just removed from the plan.</param>
    /// <param name="now">Current time, UTC.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The planning data of the night.</returns>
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

    /// <summary>Loads the nights of a forecast with their published plans.</summary>
    /// <param name="nights">Nights to load the data for.</param>
    /// <param name="published">Assignments of the published plans by night.</param>
    /// <param name="now">Current time, UTC.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The planning data of each night with its published plan.</returns>
    public async Task<List<ForecastNight>> LoadHorizonAsync(
        IReadOnlyList<Night> nights,
        IReadOnlyDictionary<int, IReadOnlyList<DraftAssignment>> published,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        return await LoadNightsAsync(nights, await LoadTelescopesAsync(nights, cancellationToken), published, now, cancellationToken);
    }

    /// <summary>Loads one night of several sites for planning them together.</summary>
    /// <param name="nights">Nights to load the data for.</param>
    /// <param name="now">Current time, UTC.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The planning data of each site.</returns>
    public async Task<List<SiteSnapshot>> LoadSitesAsync(IReadOnlyList<Night> nights, DateTimeOffset now, CancellationToken cancellationToken)
    {
        //One night per site, with the pending blocks only.
        Dictionary<int, List<PlanningTelescope>> telescopes = await LoadTelescopesAsync(nights, cancellationToken);
        return ToSites(await LoadNightsAsync(nights, telescopes, NoPlans, now, cancellationToken));
    }

    /// <summary>Loads one night of several sites for choosing the instruments to install.</summary>
    /// <param name="nights">Nights to load the data for.</param>
    /// <param name="telescopes">All the telescopes of the sites.</param>
    /// <param name="instruments">All the instruments of the sites.</param>
    /// <param name="now">Current time, UTC.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The planning data of each site.</returns>
    public async Task<List<SiteSnapshot>> LoadConfigurationsAsync(
        IReadOnlyList<Night> nights,
        IReadOnlyList<Telescope> telescopes,
        IReadOnlyList<Instrument> instruments,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        //As if every instrument were installed on every telescope that it is compatible with.
        Dictionary<int, List<PlanningTelescope>> possible = nights.ToDictionary(n => n.Id, ToTelescopes);
        return ToSites(await LoadNightsAsync(nights, possible, NoPlans, now, cancellationToken));

        List<PlanningTelescope> ToTelescopes(Night night)
        {
            return telescopes.Where(t => t.SiteId == night.SiteId).Select(t => ToPlanning(t, CompatibleWith(t))).ToList();
        }

        List<PlanningInstrument> CompatibleWith(Telescope telescope)
        {
            return instruments.Where(i => i.IsCompatibleWith(telescope.Id)).Select(i => new PlanningInstrument(i.Id, i.Capabilities)).ToList();
        }
    }
    #endregion
}