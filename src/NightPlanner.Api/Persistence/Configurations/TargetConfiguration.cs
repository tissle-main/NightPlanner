using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.Targets;

namespace NightPlanner.Api.Persistence.Configurations;

internal sealed class TargetConfiguration : IEntityTypeConfiguration<Target>
{
    #region IEntityTypeConfiguration<Target>
    public void Configure(EntityTypeBuilder<Target> builder)
    {
        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                name: "ck_targets_right_ascension",
                sql: FormattableString.Invariant($"right_ascension_deg >= 0 AND right_ascension_deg < {Target.FullCircleDeg}")
            );
            table.HasCheckConstraint(
                name: "ck_targets_declination",
                sql: FormattableString.Invariant($"declination_deg BETWEEN {Target.MinDeclinationDeg} AND {Target.MaxDeclinationDeg}")
            );
        });
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Name).HasMaxLength(Limits.NameMaxLength);
        builder.HasIndex(t => t.Name).IsUnique();
    }
    #endregion
}