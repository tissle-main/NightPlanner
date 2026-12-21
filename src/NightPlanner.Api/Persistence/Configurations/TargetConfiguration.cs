using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NightPlanner.Domain.Targets;

namespace NightPlanner.Api.Persistence.Configurations;

internal sealed class TargetConfiguration : IEntityTypeConfiguration<Target>
{
    #region IEntityTypeConfiguration<Target>
    public void Configure(EntityTypeBuilder<Target> builder)
    {
        builder.ToTable(static table =>
        {
            table.HasCheckConstraint("ck_targets_right_ascension", "right_ascension_deg >= 0 AND right_ascension_deg < 360");
            table.HasCheckConstraint("ck_targets_declination", "declination_deg BETWEEN -90 AND 90");
        });
        builder.HasKey(static t => t.Id);
        builder.Property(static t => t.Name).HasMaxLength(100);
        builder.HasIndex(static t => t.Name).IsUnique();
    }
    #endregion
}