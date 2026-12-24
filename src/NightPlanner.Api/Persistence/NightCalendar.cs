using Microsoft.EntityFrameworkCore;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Api.Persistence;

internal sealed class NightCalendar(AppDbContext thisDb)
{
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
    public async Task<DateOnly?> FindFirstOpenAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        //A series is not bound to a site, so a night is over only when it has ended at every site.
        List<(DateOnly Open, DateOnly Next)> dates = await ReadAsync(now, cancellationToken);
        return dates.Count == 0 ? null : dates.Min(d => d.Open);
    }
    public async Task<DateOnly?> FindNextAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        List<(DateOnly Open, DateOnly Next)> dates = await ReadAsync(now, cancellationToken);
        return dates.Count == 0 ? null : dates.Max(d => d.Next);
    }
}