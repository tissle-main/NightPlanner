using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Programs;
using NightPlanner.Domain.Targets;

namespace NightPlanner.Api.Persistence.Configurations;

internal sealed class ObservationBlockConfiguration : IEntityTypeConfiguration<ObservationBlock>
{
    #region IEntityTypeConfiguration<ObservationBlock>
    public void Configure(EntityTypeBuilder<ObservationBlock> builder)
    {
        builder.ToTable(static table =>
        {
            table.HasCheckConstraint("ck_observation_blocks_duration", FormattableString.Invariant($"duration_minutes BETWEEN {ObservationBlock.MinDurationMinutes} AND {ObservationBlock.MaxDurationMinutes}"));
            table.HasCheckConstraint("ck_observation_blocks_max_cloud_cover", FormattableString.Invariant($"max_cloud_cover BETWEEN {Limits.PercentMin} AND {Limits.PercentMax}"));
            table.HasCheckConstraint("ck_observation_blocks_max_seeing", "max_seeing > 0");
            table.HasCheckConstraint("ck_observation_blocks_start_window", "(earliest_start IS NULL) = (latest_start IS NULL) AND earliest_start <= latest_start");
            table.HasCheckConstraint("ck_observation_blocks_failed_attempts", FormattableString.Invariant($"failed_attempts BETWEEN 0 AND {ObservationBlock.MaxFailedAttempts}"));
        });
        builder.HasKey(static o => o.Id);
        builder.PrimitiveCollection(static o => o.RequiredCapabilities).ElementType().HasMaxLength(Capabilities.NameMaxLength);
        builder.Property(static o => o.MaxCloudCover).HasPrecision(5, 2);
        builder.Property(static o => o.MaxSeeing).HasPrecision(5, 2);
        builder.Property(static o => o.Status).HasConversion<string>().HasMaxLength(ColumnLengths.EnumName);
        builder.Property(static o => o.LastReturnReason).HasConversion<string>().HasMaxLength(ColumnLengths.EnumName);
        builder.HasIndex(static o => new { o.Status, o.ProgramId });
        builder.HasOne<ScienceProgram>().WithMany().HasForeignKey(static o => o.ProgramId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Target>().WithMany().HasForeignKey(static o => o.TargetId).OnDelete(DeleteBehavior.Restrict);
        builder.OwnsMany(static o => o.Dependencies, static dependency =>
        {
            dependency.ToTable("dependencies", static table =>
            {
                table.HasCheckConstraint("ck_dependencies_lag", "lag_minutes >= 0");
                table.HasCheckConstraint("ck_dependencies_not_self", "predecessor_id <> observation_block_id");
            });
            dependency.WithOwner().HasForeignKey("ObservationBlockId");
            dependency.HasKey("ObservationBlockId", nameof(Dependency.PredecessorId));
            dependency.HasOne<ObservationBlock>().WithMany().HasForeignKey(static d => d.PredecessorId).OnDelete(DeleteBehavior.Restrict);
            dependency.HasIndex(static d => d.PredecessorId);
        });
    }
    #endregion
}