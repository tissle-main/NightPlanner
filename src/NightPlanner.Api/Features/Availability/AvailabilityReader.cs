using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Sites;
using NightPlanner.Domain.Targets;
using NightPlanner.Domain.Weather;
using NightPlanner.Planning;
using NightPlanner.Planning.Availability;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Api.Features.Availability;

/// <summary>Loads the needed data and searches for free time night by night.</summary>
/// <param name="thisDb">Database of the application.</param>
/// <param name="thisTimeProvider">Source of the current time.</param>
internal sealed class AvailabilityReader(AppDbContext thisDb, TimeProvider thisTimeProvider)
{
    #region Static
    /// <summary>Number of nights loaded first.</summary>
    private const int FirstBatchNights = 6;

    /// <summary>Largest number of nights loaded at once.</summary>
    private const int MaxBatchNights = 48;

    /// <summary>Returns the telescopes of the night that have a suitable instrument.</summary>
    /// <param name="night">Night with its installed instruments.</param>
    /// <param name="instruments">Suitable instruments by identifier.</param>
    /// <returns>The telescopes of the night that have a suitable instrument.</returns>
    private static List<PlanningTelescope> TelescopesOf(Night night, Dictionary<int, PlanningInstrument> instruments)
    {
        //The change-over and slewing do not affect free time, so the telescopes themselves are not read.
        IEnumerable<InstrumentInstallation> suitable = night.Installations.Where(i => instruments.ContainsKey(i.InstrumentId));
        IEnumerable<PlanningTelescope> telescopes = suitable.GroupBy(i => i.TelescopeId).Select(
            g => new PlanningTelescope(
                Id: g.Key,
                ChangeOverMinutes: 0,
                SlewRateDegPerMin: 1d,
                SettleMinutes: 0,
                InstalledInstruments: g.Select(i => instruments[i.InstrumentId]).ToList()
            )
        );
        return telescopes.ToList();
    }
    #endregion

    #region Instance
    /// <summary>Loads the instruments with all the required capabilities.</summary>
    /// <param name="required">Capabilities that a single instrument must have.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The instruments with all the required capabilities.</returns>
    private async Task<Dictionary<int, PlanningInstrument>> LoadInstrumentsAsync(
        IReadOnlyList<string> required,
        CancellationToken cancellationToken
    )
    {
        IQueryable<PlanningInstrument> all = thisDb.Instruments.Select(i => new PlanningInstrument(i.Id, i.Capabilities));
        List<PlanningInstrument> instruments = await all.ToListAsync(cancellationToken);
        return instruments.Where(i => Capabilities.Covers(i.Capabilities, required)).ToDictionary(i => i.Id);
    }

    /// <summary>Loads the nights of the period on which a suitable instrument is installed.</summary>
    /// <param name="from">Start of the period, UTC.</param>
    /// <param name="to">End of the period, UTC, exclusive.</param>
    /// <param name="instrumentIds">Identifiers of the suitable instruments.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The nights of the period on which a suitable instrument is installed.</returns>
    private async Task<List<Night>> LoadNightsAsync(
        DateTimeOffset from,
        DateTimeOffset to,
        IReadOnlyCollection<int> instrumentIds,
        CancellationToken cancellationToken
    )
    {
        IQueryable<Night> nights = thisDb.Nights.AsNoTracking().Where(
            n => n.End > from && n.Start < to && n.Installations.Any(i => instrumentIds.Contains(i.InstrumentId))
        );
        return await nights.OrderBy(n => n.Start).ThenBy(n => n.Id).ToListAsync(cancellationToken);
    }

    /// <summary>Loads the assignments of the published plans by night.</summary>
    /// <param name="nightIds">Identifiers of the nights.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The assignments of the published plans by night.</returns>
    private async Task<ILookup<int, DraftAssignment>> LoadOccupiedAsync(int[] nightIds, CancellationToken cancellationToken)
    {
        IQueryable<NightPlan> plans = thisDb.NightPlans.Where(p => p.Status == NightPlanStatus.Published && nightIds.Contains(p.NightId));
        var occupied = plans.SelectMany(
            collectionSelector: p => p.Assignments,
            resultSelector: static (p, a) => new { p.NightId, a.ObservationBlockId, a.TelescopeId, a.InstrumentId, a.Start, a.End }
        );
        var loaded = await occupied.ToListAsync(cancellationToken);
        return loaded.ToLookup(
            keySelector: a => a.NightId,
            elementSelector: a => new DraftAssignment(a.ObservationBlockId, a.TelescopeId, a.InstrumentId, a.Start, a.End)
        );
    }

    /// <summary>Loads the forecast for the nights by site.</summary>
    /// <param name="nights">Nights to load the data for.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The forecast for the nights by site.</returns>
    private async Task<ILookup<int, WeatherForecastHour>> LoadWeatherAsync(Night[] nights, CancellationToken cancellationToken)
    {
        //Forecast intervals last an hour, so the one that covers the start of a night begins less than an hour before it.
        int[] siteIds = nights.Select(n => n.SiteId).Distinct().ToArray();
        DateTimeOffset from = nights.Min(n => n.Start).AddHours(-1);
        DateTimeOffset to = nights.Max(n => n.End);
        IQueryable<WeatherForecastHour> hours = thisDb.WeatherForecastHours.AsNoTracking().Where(
            w => siteIds.Contains(w.SiteId) && w.Start > from && w.Start < to
        );
        List<WeatherForecastHour> loaded = await hours.ToListAsync(cancellationToken);
        return loaded.ToLookup(w => w.SiteId);
    }

    /// <summary>Loads the maintenance windows during the nights.</summary>
    /// <param name="nights">Nights to load the data for.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The maintenance windows during the nights.</returns>
    private async Task<List<MaintenanceWindow>> LoadMaintenanceAsync(Night[] nights, CancellationToken cancellationToken)
    {
        DateTimeOffset from = nights.Min(n => n.Start);
        DateTimeOffset to = nights.Max(n => n.End);
        return await thisDb.MaintenanceWindows.AsNoTracking().Where(w => w.Start < to && w.End > from).ToListAsync(cancellationToken);
    }

    /// <summary>Loads the visibility of the target by night; empty when no target is given.</summary>
    /// <param name="nightIds">Identifiers of the nights.</param>
    /// <param name="targetId">Identifier of the target; null when it does not matter.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The visibility of the target by night; empty when no target is given.</returns>
    private async Task<ILookup<int, VisibilityWindow>> LoadVisibilityAsync(int[] nightIds, int? targetId, CancellationToken cancellationToken)
    {
        if(targetId is not int requested)
        {
            return Enumerable.Empty<VisibilityWindow>().ToLookup(w => w.NightId);
        }
        IQueryable<VisibilityWindow> windows = thisDb.VisibilityWindows.AsNoTracking().Where(
            w => w.TargetId == requested && nightIds.Contains(w.NightId)
        );
        List<VisibilityWindow> loaded = await windows.ToListAsync(cancellationToken);
        return loaded.ToLookup(w => w.NightId);
    }

    /// <summary>Searches a batch of nights.</summary>
    /// <param name="nights">Nights to load the data for.</param>
    /// <param name="request">Requirements for the free time.</param>
    /// <param name="instruments">Suitable instruments by identifier.</param>
    /// <param name="now">Current time, UTC.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The free intervals of the batch, ordered by start.</returns>
    private async Task<List<FreeIntervalResponse>> FindAsync(
        Night[] nights,
        AvailabilityRequest request,
        Dictionary<int, PlanningInstrument> instruments,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        int[] nightIds = nights.Select(n => n.Id).ToArray();
        ILookup<int, DraftAssignment> occupied = await LoadOccupiedAsync(nightIds, cancellationToken);
        ILookup<int, WeatherForecastHour> weather = await LoadWeatherAsync(nights, cancellationToken);
        ILookup<int, VisibilityWindow> visibility = await LoadVisibilityAsync(nightIds, request.TargetId, cancellationToken);
        List<MaintenanceWindow> maintenance = await LoadMaintenanceAsync(nights, cancellationToken);

        List<FreeIntervalResponse> found = [];
        foreach(Night night in nights)
        {
            PlanningSnapshot snapshot = new(
                NightDate: night.Date,
                Night: night.Interval,
                Now: now,
                Telescopes: TelescopesOf(night, instruments),
                Targets: [],
                Weather: weather[night.SiteId].Where(w => w.Start < night.End && w.End > night.Start).ToList(),
                Moon: [],
                MaintenanceWindows: maintenance.Where(w => w.Interval.Overlaps(night.Interval)).ToList(),
                VisibilityWindows: visibility[night.Id].ToList(),
                Programs: [],
                Blocks: []
            );
            IReadOnlyList<FreeInterval> free = AvailabilitySearch.Find(new PublishedNight(snapshot, occupied[night.Id].ToList()), request);
            found.AddRange(free.Select(f => new FreeIntervalResponse(night.SiteId, f.TelescopeId, f.InstrumentId, f.Start, f.End)));
        }
        return found;
    }

    /// <summary>Returns the earliest free intervals, up to the limit.</summary>
    /// <param name="request">Requirements for the free time.</param>
    /// <param name="limit">Largest number of intervals to return.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The earliest free intervals, up to the limit.</returns>
    public async Task<AvailabilityResponse> ReadAsync(AvailabilityRequest request, int limit, CancellationToken cancellationToken)
    {
        //One snapshot for all queries: otherwise a plan could be combined with a forecast that has already replaced it.
        await using IDbContextTransaction transaction = await thisDb.Database.BeginTransactionAsync(
            isolationLevel: IsolationLevel.RepeatableRead,
            cancellationToken: cancellationToken
        );
        DateTimeOffset now = thisTimeProvider.GetUtcNow();
        DateTimeOffset from = request.From > now ? request.From : now;
        Dictionary<int, PlanningInstrument> instruments = await LoadInstrumentsAsync(request.RequiredCapabilities, cancellationToken);
        List<Night> nights = await LoadNightsAsync(from, request.To, instruments.Keys, cancellationToken);

        List<FreeIntervalResponse> found = [];
        int batchSize = FirstBatchNights;
        int read = 0;
        while(NeedsNextBatch())
        {
            Night[] batch = nights.Skip(read).Take(batchSize).ToArray();
            found.AddRange(await FindAsync(batch, request, instruments, now, cancellationToken));
            read += batch.Length;
            batchSize = Math.Min(batchSize * 2, MaxBatchNights);
        }
        IEnumerable<FreeIntervalResponse> ordered = found.OrderBy(f => f.Start).ThenBy(f => f.TelescopeId).ThenBy(f => f.InstrumentId);
        return new AvailabilityResponse(ordered.Take(limit).ToList());

        bool NeedsNextBatch()
        {
            //Nights are ordered by start, so the rest of them cannot give an interval that begins earlier than the next night.
            return read < nights.Count && found.Count(f => f.Start < nights[read].Start) < limit;
        }
    }
    #endregion
}