using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NightPlanner.Api.Jobs;

namespace NightPlanner.Api.Persistence.Configurations;

/// <summary>Maps background jobs to the database.</summary>
internal sealed class BackgroundJobConfiguration : IEntityTypeConfiguration<BackgroundJob>
{
    #region IEntityTypeConfiguration<BackgroundJob>
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<BackgroundJob> builder)
    {
        builder.ToTable("background_jobs", table =>
        {
            table.HasCheckConstraint(
                name: "ck_background_jobs_attempts",
                sql: FormattableString.Invariant($"attempts BETWEEN 0 AND {BackgroundJob.MaxAttempts}")
            );
            table.HasCheckConstraint(
                name: "ck_background_jobs_progress",
                sql: FormattableString.Invariant($"progress BETWEEN 0 AND {BackgroundJob.MaxProgress}")
            );
        });
        builder.HasKey(j => j.Id);
        builder.Property(j => j.Id).ValueGeneratedNever();
        builder.Property(j => j.Sequence).UseIdentityAlwaysColumn();
        builder.Property(j => j.Type).HasMaxLength(BackgroundJob.TypeMaxLength);
        builder.Property(j => j.PartitionKey).HasMaxLength(BackgroundJob.PartitionKeyMaxLength);
        builder.Property(j => j.Payload).HasColumnType("jsonb");
        builder.Property(j => j.Result).HasColumnType("jsonb");
        builder.Property(j => j.TraceParent).HasMaxLength(BackgroundJob.TraceParentMaxLength);

        //A worker that has lost its connection has also lost the lock of the partition. Every start changes the attempt, so such a worker
        //cannot save anything after another one has taken the job over.
        builder.Property(j => j.Status).HasConversion<string>().HasMaxLength(ColumnLengths.EnumName).IsConcurrencyToken();
        builder.Property(j => j.Attempts).IsConcurrencyToken();
        builder.Property(j => j.ErrorCode).HasMaxLength(BackgroundJob.ErrorCodeMaxLength);
        builder.Ignore(j => j.HasAttemptsLeft);

        //Only the jobs that still have to run: finished ones stay in the table but not in the index.
        builder.HasIndex(j => new { j.PartitionKey, j.Sequence }).HasFilter($"status IN ('{JobStatus.Queued}', '{JobStatus.Running}')");
    }
    #endregion
}