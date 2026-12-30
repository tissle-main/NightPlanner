using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Persistence;

namespace NightPlanner.Api.Jobs;

/// <summary>Database locks of the job queue.</summary>
internal static class JobLock
{
    /// <summary>Key of the locks for adding jobs.</summary>
    private const int EnqueueScope = 1;

    /// <summary>Key of the locks for running jobs.</summary>
    private const int RunScope = 2;

    /// <summary>Lets only one transaction at a time add jobs to the partition.</summary>
    /// <param name="db">Database of the application.</param>
    /// <param name="partitionKey">Key of the partition.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Task that completes when the work is done.</returns>
    public static async Task LockEnqueueAsync(this AppDbContext db, string partitionKey, CancellationToken cancellationToken)
    {
        //The first key of a two-key advisory lock keeps the two purposes apart; the second one is the hash of the partition.
        //Partitions with the same hash only wait for each other.
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({EnqueueScope}, hashtext({partitionKey}))", cancellationToken);
    }

    /// <summary>Tries to take the right to run the jobs of the partition; the lock is held by the connection.</summary>
    /// <param name="db">Database of the application.</param>
    /// <param name="partitionKey">Key of the partition.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns><c>true</c> if the lock was taken; <c>false</c> if another worker holds it.</returns>
    public static async Task<bool> TryLockRunAsync(this AppDbContext db, string partitionKey, CancellationToken cancellationToken)
    {
        IQueryable<bool> locked = db.Database.SqlQuery<bool>($"SELECT pg_try_advisory_lock({RunScope}, hashtext({partitionKey})) AS \"Value\"");
        return await locked.SingleAsync(cancellationToken);
    }

    /// <summary>Gives up the right to run the jobs of the partition.</summary>
    /// <param name="db">Database of the application.</param>
    /// <param name="partitionKey">Key of the partition.</param>
    /// <returns>Task that completes when the work is done.</returns>
    public static async Task UnlockRunAsync(this AppDbContext db, string partitionKey)
    {
        //Not cancellable: a pooled connection would keep the lock after the job is abandoned.
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_unlock({RunScope}, hashtext({partitionKey}))", CancellationToken.None);
    }
}