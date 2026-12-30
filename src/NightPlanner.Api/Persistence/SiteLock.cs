using Microsoft.EntityFrameworkCore;

namespace NightPlanner.Api.Persistence;

/// <summary>Row lock of a site.</summary>
internal static class SiteLock
{
    /// <summary>Locks the site until the end of the transaction.</summary>
    /// <param name="db">Database of the application.</param>
    /// <param name="siteId">Identifier of the site.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Task that completes when the work is done.</returns>
    public static async Task LockSiteAsync(this AppDbContext db, int siteId, CancellationToken cancellationToken)
    {
        //Two requests with data for the same new hour would otherwise both insert it.
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM sites WHERE id = {siteId} FOR NO KEY UPDATE", cancellationToken);
    }
}