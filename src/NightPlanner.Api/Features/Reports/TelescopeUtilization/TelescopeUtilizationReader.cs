using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Weather;
using NightPlanner.Planning.Reports;

namespace NightPlanner.Api.Features.Reports.TelescopeUtilization;

/// <summary>Loads the use of telescopes by night.</summary>
/// <param name="thisDb">Database of the application.</param>
internal sealed class TelescopeUtilizationReader(AppDbContext thisDb)
{
    /// <summary>Loads the weather forecast by night.</summary>
    /// <param name="nights">Query of the nights of the report.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The weather forecast by night.</returns>
    private async Task<ILookup<int, WeatherForecastHour>> LoadForecastAsync(IQueryable<Night> nights, CancellationToken cancellationToken)
    {
        //A forecast interval lasts an hour, so the one that covers the start of a night begins less than an hour before it.
        var query = nights.SelectMany(
            collectionSelector: night => thisDb.WeatherForecastHours.Where(
                h => h.SiteId == night.SiteId && h.Start > night.Start.AddHours(-1) && h.Start < night.End
            ),
            resultSelector: static (night, hour) => new { NightId = night.Id, Hour = hour }
        );
        var hours = await query.AsNoTracking().ToListAsync(cancellationToken);
        return hours.ToLookup(h => h.NightId, h => h.Hour);
    }

    /// <summary>Loads the completed and planned time by night and telescope.</summary>
    /// <param name="nights">Query of the nights of the report.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The time by night and telescope.</returns>
    private async Task<Dictionary<(int NightId, int TelescopeId), ObservedMinutes>> LoadObservedAsync(
        IQueryable<Night> nights,
        CancellationToken cancellationToken
    )
    {
        //A completed block counts only for the night when it was observed, even if the plan of another night still names it.
        var plans = nights.Join(
            inner: thisDb.NightPlans,
            outerKeySelector: n => n.Id,
            innerKeySelector: p => p.NightId,
            resultSelector: static (night, plan) => new { Night = night, Plan = plan }
        );
        var assignments = plans.SelectMany(
            collectionSelector: x => x.Plan.Assignments,
            resultSelector: static (x, assignment) => new { x.Night, x.Plan, Assignment = assignment }
        );
        var observations = assignments.Join(
            inner: thisDb.ObservationBlocks,
            outerKeySelector: x => x.Assignment.ObservationBlockId,
            innerKeySelector: b => b.Id,
            resultSelector: static (x, block) => new
            {
                NightId = x.Night.Id,
                x.Assignment.TelescopeId,
                block.DurationMinutes,
                IsCompleted = x.Plan.Status != NightPlanStatus.Draft
                    && block.Status == ObservationBlockStatus.Completed
                    && block.StartedAt >= x.Night.Start
                    && block.StartedAt < x.Night.End,

                IsScheduled = x.Plan.Status == NightPlanStatus.Published
                    && (block.Status == ObservationBlockStatus.Scheduled || block.Status == ObservationBlockStatus.InProgress),
            }
        );
        var counted = observations.Where(o => o.IsCompleted || o.IsScheduled);
        var query = counted.GroupBy(o => new { o.NightId, o.TelescopeId }).Select(
            g => new
            {
                g.Key.NightId,
                g.Key.TelescopeId,
                Completed = g.Sum(o => o.IsCompleted ? o.DurationMinutes : 0),
                Scheduled = g.Sum(o => o.IsCompleted ? 0 : o.DurationMinutes),
            }
        );
        var minutes = await query.ToListAsync(cancellationToken);
        return minutes.ToDictionary(m => (m.NightId, m.TelescopeId), m => new ObservedMinutes(m.Completed, m.Scheduled));
    }

    /// <summary>Loads the imported time by night and telescope.</summary>
    /// <param name="nights">Query of the nights of the report.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The time by night and telescope, in minutes.</returns>
    private async Task<Dictionary<(int NightId, int TelescopeId), int>> LoadArchivedAsync(
        IQueryable<Night> nights,
        CancellationToken cancellationToken
    )
    {
        //Like a completed block, an archived one belongs to the night in which it started.
        var telescopes = nights.Join(
            inner: thisDb.Telescopes,
            outerKeySelector: n => n.SiteId,
            innerKeySelector: t => t.SiteId,
            resultSelector: static (night, telescope) => new { Night = night, TelescopeId = telescope.Id }
        );
        var archived = telescopes.SelectMany(
            collectionSelector: x => thisDb.ArchivedAssignments.Where(
                a => a.TelescopeId == x.TelescopeId && a.Start >= x.Night.Start && a.Start < x.Night.End
            ),
            resultSelector: static (x, assignment) => new
            {
                NightId = x.Night.Id,
                x.TelescopeId,
                Minutes = (assignment.End - assignment.Start).TotalMinutes,
            }
        );
        var query = archived.GroupBy(a => new { a.NightId, a.TelescopeId }).Select(
            g => new { g.Key.NightId, g.Key.TelescopeId, Minutes = g.Sum(a => a.Minutes) }
        );
        var minutes = await query.ToListAsync(cancellationToken);
        return minutes.ToDictionary(m => (m.NightId, m.TelescopeId), m => (int)m.Minutes);
    }

    /// <summary>Returns the use of every telescope on every night of the period.</summary>
    /// <param name="from">First night.</param>
    /// <param name="to">End of the period, exclusive.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The use of every telescope on every night of the period.</returns>
    public async Task<List<TelescopeNight>> ReadAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        //One snapshot for all queries: otherwise a plan could be combined with a forecast that has already replaced it.
        await using IDbContextTransaction transaction = await thisDb.Database.BeginTransactionAsync(
            isolationLevel: IsolationLevel.RepeatableRead,
            cancellationToken: cancellationToken
        );
        IQueryable<Night> requested = thisDb.Nights.Where(n => n.Date >= from && n.Date < to);
        var nights = await requested.Select(n => new { n.Id, n.SiteId, n.Date, n.Start, n.End }).ToListAsync(cancellationToken);
        var telescopes = await thisDb.Telescopes.Select(t => new { t.Id, t.SiteId }).ToListAsync(cancellationToken);
        ILookup<int, int> telescopesBySite = telescopes.ToLookup(t => t.SiteId, t => t.Id);
        ILookup<int, WeatherForecastHour> forecast = await LoadForecastAsync(requested, cancellationToken);
        Dictionary<(int NightId, int TelescopeId), ObservedMinutes> observed = await LoadObservedAsync(requested, cancellationToken);
        Dictionary<(int NightId, int TelescopeId), int> archived = await LoadArchivedAsync(requested, cancellationToken);

        List<TelescopeNight> result = [];
        foreach(var night in nights)
        {
            TimeInterval interval = new(night.Start, night.End);
            int closedMinutes = SiteClosure.MinutesOf(interval, forecast[night.Id]);
            foreach(int telescopeId in telescopesBySite[night.SiteId])
            {
                ObservedMinutes minutes = observed.GetValueOrDefault((night.Id, telescopeId));
                result.Add(new TelescopeNight(
                    SiteId: night.SiteId,
                    TelescopeId: telescopeId,
                    Date: night.Date,
                    NightMinutes: interval.DurationMinutes,
                    ClosedMinutes: closedMinutes,
                    CompletedMinutes: minutes.Completed,
                    ScheduledMinutes: minutes.Scheduled,
                    ArchivedMinutes: archived.GetValueOrDefault((night.Id, telescopeId))
                ));
            }
        }
        return result;
    }
}