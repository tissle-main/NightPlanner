using Microsoft.EntityFrameworkCore;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Api.Persistence;

/// <summary>Finds the current dates of nights across all the sites.</summary>
/// <param name="thisDb">Database of the application.</param>
internal sealed class NightCalendar(AppDbContext thisDb)
{
    /// <summary>Returns for every site the first night that has not ended and the next night to start.</summary>
    /// <param name="now">Current time, UTC.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The first open and the next night of every site.</returns>
    private async Task<List<(DateOnly Open, DateOnly Next)>> ReadAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        List<Site> sites = await thisDb.Sites.AsNoTracking().ToListAsync(cancellationToken);

        //Only the night that is going on differs from the calendar: it keeps its date after midnight.
        IQueryable<Night> running = thisDb.Nights.AsNoTracking().Where(n => n.Start <= now && n.End > now);
        ILookup<int, DateOnly> runningBySite = (await running.ToListAsync(cancellationToken)).ToLookup(n => n.SiteId, n => n.Date);
        return sites.Select(ToDates).ToList();

        (DateOnly Open, DateOnly Next) ToDates(Site site)
        {
            DateOnly today = Night.DateOf(site, now);
            DateOnly open = runningBySite[site.Id].Append(today).Min();
            DateOnly next = runningBySite[site.Id].Contains(today) ? today.AddDays(1) : today;
            return (open, next);
        }
    }

    /// <summary>Returns the earliest night that has not ended at some site, or null when there are no sites.</summary>
    /// <param name="now">Current time, UTC.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The earliest night that has not ended at some site, or null when there are no sites.</returns>
    public async Task<DateOnly?> FindFirstOpenAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        //A series is not bound to a site, so a night is over only when it has ended at every site.
        List<(DateOnly Open, DateOnly Next)> dates = await ReadAsync(now, cancellationToken);
        return dates.Count == 0 ? null : dates.Min(d => d.Open);
    }

    /// <summary>Returns the earliest night that has not started at any site, or null when there are no sites.</summary>
    /// <param name="now">Current time, UTC.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The earliest night that has not started at any site, or null when there are no sites.</returns>
    public async Task<DateOnly?> FindNextAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        List<(DateOnly Open, DateOnly Next)> dates = await ReadAsync(now, cancellationToken);
        return dates.Count == 0 ? null : dates.Max(d => d.Next);
    }
}