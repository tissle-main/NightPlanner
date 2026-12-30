using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NightPlanner.Domain.Programs;
using NightPlanner.Domain.Series;

namespace NightPlanner.Api.Persistence.Configurations;

/// <summary>Maps series to the database.</summary>
internal sealed class CadenceSeriesConfiguration : IEntityTypeConfiguration<CadenceSeries>
{
    #region IEntityTypeConfiguration<CadenceSeries>
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<CadenceSeries> builder)
    {
        builder.ToTable("cadence_series", table =>
        {
            table.HasCheckConstraint(
                name: "ck_cadence_series_instances",
                sql: FormattableString.Invariant($"instance_count BETWEEN {CadenceSeries.MinInstances} AND {CadenceSeries.MaxInstances}")
            );
            table.HasCheckConstraint(
                name: "ck_cadence_series_period",
                sql: FormattableString.Invariant($"period_nights BETWEEN {CadenceSeries.MinPeriodNights} AND {CadenceSeries.MaxPeriodNights}")
            );
            table.HasCheckConstraint("ck_cadence_series_tolerance", "tolerance_nights >= 0 AND 2 * tolerance_nights < period_nights");
        });
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(ColumnLengths.EnumName);
        builder.HasOne<ScienceProgram>().WithMany().HasForeignKey(s => s.ProgramId).OnDelete(DeleteBehavior.Restrict);
    }
    #endregion
}