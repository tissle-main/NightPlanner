using Microsoft.EntityFrameworkCore;

namespace NightPlanner.Api.Persistence;

internal static class PlanLock
{
    public static async Task LockNightAsync(this AppDbContext db, int nightId, CancellationToken cancellationToken)
    {
        //Every change of the published plan of a night, its publication included, goes through this row.
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM nights WHERE id = {nightId} FOR NO KEY UPDATE", cancellationToken);
    }
    public static async Task LockNightsAsync(this AppDbContext db, IReadOnlyCollection<int> nightIds, CancellationToken cancellationToken)
    {
        int[] ids = nightIds.ToArray();
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM nights WHERE id = ANY({ids}) ORDER BY id FOR NO KEY UPDATE", cancellationToken);
    }
    public static async Task LockProgramsAsync(this AppDbContext db, IReadOnlyCollection<int> programIds, CancellationToken cancellationToken)
    {
        //Plans of different sites share programs. The same order of locks everywhere keeps two transactions from waiting for each other.
        int[] ids = programIds.ToArray();
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM programs WHERE id = ANY({ids}) ORDER BY id FOR NO KEY UPDATE", cancellationToken);
    }
    public static async Task LockAllProgramsAsync(this AppDbContext db, CancellationToken cancellationToken)
    {
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM programs ORDER BY id FOR NO KEY UPDATE", cancellationToken);
    }
}