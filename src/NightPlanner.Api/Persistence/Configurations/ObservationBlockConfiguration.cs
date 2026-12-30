using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Programs;
using NightPlanner.Domain.Series;
using NightPlanner.Domain.Targets;

namespace NightPlanner.Api.Persistence.Configurations;

/// <summary>Maps observation blocks and their dependencies to the database.</summary>
internal sealed class ObservationBlockConfiguration : IEntityTypeConfiguration<ObservationBlock>
{
    #region IEntityTypeConfiguration<ObservationBlock>
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<ObservationBlock> builder)
    {
        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                name: "ck_observation_blocks_duration",
                sql: FormattableString.Invariant(
                    formattable: $"duration_minutes BETWEEN {ObservationBlock.MinDurationMinutes} AND {ObservationBlock.MaxDurationMinutes}"
                )
            );
            table.HasCheckConstraint(
                name: "ck_observation_blocks_max_cloud_cover",
                sql: FormattableString.Invariant($"max_cloud_cover BETWEEN {Limits.PercentMin} AND {Limits.PercentMax}")
            );
            table.HasCheckConstraint("ck_observation_blocks_max_seeing", "max_seeing > 0");
            table.HasCheckConstraint(
                name: "ck_observation_blocks_max_moon_illumination",
                sql: FormattableString.Invariant($"max_moon_illumination BETWEEN {Limits.PercentMin} AND {Limits.PercentMax}")
            );
            table.HasCheckConstraint(
                name: "ck_observation_blocks_min_moon_distance",
                sql: FormattableString.Invariant($"min_moon_distance_deg BETWEEN 0 AND {ObservationBlock.MaxMoonDistanceDeg}")
            );
            table.HasCheckConstraint(
                name: "ck_observation_blocks_start_window",
                sql: "(earliest_start IS NULL) = (latest_start IS NULL) AND earliest_start <= latest_start"
            );

            //Only a target of opportunity has no program, and it always has a window.
            table.HasCheckConstraint("ck_observation_blocks_owner", "program_id IS NOT NULL OR earliest_start IS NOT NULL");
            table.HasCheckConstraint(
                name: "ck_observation_blocks_failed_attempts",
                sql: FormattableString.Invariant($"failed_attempts BETWEEN 0 AND {ObservationBlock.MaxFailedAttempts}")
            );
            table.HasCheckConstraint(
                name: "ck_observation_blocks_series",
                sql: "num_nulls(series_id, series_index, first_night, last_night) IN (0, 4) AND first_night <= last_night"
            );
        });
        builder.HasKey(o => o.Id);
        builder.PrimitiveCollection(o => o.RequiredCapabilities).ElementType().HasMaxLength(Capabilities.NameMaxLength);
        builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(ColumnLengths.EnumName);
        builder.Property(o => o.LastReturnReason).HasConversion<string>().HasMaxLength(ColumnLengths.EnumName);
        builder.HasIndex(o => new { o.Status, o.ProgramId });
        builder.HasOne<ScienceProgram>().WithMany().HasForeignKey(o => o.ProgramId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(o => new { o.SeriesId, o.SeriesIndex }).IsUnique();
        builder.HasOne<CadenceSeries>().WithMany().HasForeignKey(o => o.SeriesId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Target>().WithMany().HasForeignKey(o => o.TargetId).OnDelete(DeleteBehavior.Restrict);
        builder.OwnsMany(o => o.Dependencies, dependency =>
        {
            dependency.ToTable("dependencies", table =>
            {
                table.HasCheckConstraint("ck_dependencies_lag", "lag_minutes >= 0");
                table.HasCheckConstraint("ck_dependencies_not_self", "predecessor_id <> observation_block_id");
            });
            dependency.WithOwner().HasForeignKey("ObservationBlockId");
            dependency.HasKey("ObservationBlockId", nameof(Dependency.PredecessorId));
            dependency.HasOne<ObservationBlock>().WithMany().HasForeignKey(d => d.PredecessorId).OnDelete(DeleteBehavior.Restrict);
            dependency.HasIndex(d => d.PredecessorId);
        });
    }
    #endregion
}