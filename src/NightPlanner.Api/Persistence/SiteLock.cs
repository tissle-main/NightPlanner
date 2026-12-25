using Microsoft.EntityFrameworkCore;

namespace NightPlanner.Api.Persistence;

internal static class SiteLock
{
    public static async Task LockSiteAsync(this AppDbContext db, int siteId, CancellationToken cancellationToken)
    {
        //Two requests with data for the same new hour would otherwise both insert it.
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM sites WHERE id = {siteId} FOR NO KEY UPDATE", cancellationToken);
    }
}