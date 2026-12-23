using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Persistence;

namespace NightPlanner.Api.Jobs;

internal static class JobLock
{
    private const int EnqueueScope = 1;
    private const int RunScope = 2;

    public static async Task LockEnqueueAsync(this AppDbContext db, string partitionKey, CancellationToken cancellationToken)
    {
        //The first key of a two-key advisory lock keeps the two purposes apart; the second one is the hash of the partition.
        //Partitions with the same hash only wait for each other.
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({EnqueueScope}, hashtext({partitionKey}))", cancellationToken);
    }
    public static async Task<bool> TryLockRunAsync(this AppDbContext db, string partitionKey, CancellationToken cancellationToken)
    {
        IQueryable<bool> locked = db.Database.SqlQuery<bool>($"SELECT pg_try_advisory_lock({RunScope}, hashtext({partitionKey})) AS \"Value\"");
        return await locked.SingleAsync(cancellationToken);
    }
    public static async Task UnlockRunAsync(this AppDbContext db, string partitionKey)
    {
        //Not cancellable: a pooled connection would keep the lock after the job is abandoned.
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_unlock({RunScope}, hashtext({partitionKey}))", CancellationToken.None);
    }
}