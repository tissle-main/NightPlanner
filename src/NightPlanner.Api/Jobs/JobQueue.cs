using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NightPlanner.Api.Persistence;

namespace NightPlanner.Api.Jobs;

internal sealed class JobQueue(AppDbContext thisDb, JobSignal thisSignal, TimeProvider thisTimeProvider)
{
    public async Task<BackgroundJob> EnqueueAsync(Guid id, string type, string partitionKey, string payload, CancellationToken cancellationToken)
    {
        await using IDbContextTransaction transaction = await thisDb.Database.BeginTransactionAsync(cancellationToken);

        //Sequence numbers are taken before the commit. Without the lock a later job of the partition could become visible first and run first.
        await thisDb.LockEnqueueAsync(partitionKey, cancellationToken);
        BackgroundJob job = new(id, type, partitionKey, payload, Activity.Current?.Id, thisTimeProvider.GetUtcNow());
        string status = job.Status.ToString();
        int inserted = await thisDb.Database.ExecuteSqlAsync(
            sql: $"""
                INSERT INTO background_jobs (id, type, partition_key, payload, trace_parent, created_at, status, attempts, progress)
                VALUES ({job.Id}, {job.Type}, {job.PartitionKey}, {job.Payload}::jsonb, {job.TraceParent}, {job.CreatedAt}, {status}, 0, 0)
                ON CONFLICT (id) DO NOTHING
                """,
            cancellationToken: cancellationToken
        );
        BackgroundJob stored = await thisDb.BackgroundJobs.AsNoTracking().SingleAsync(j => j.Id == id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        if(inserted == 1)
        {
            thisSignal.Notify();
        }
        return stored;
    }
}