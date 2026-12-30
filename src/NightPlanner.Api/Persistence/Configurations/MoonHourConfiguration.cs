using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.Moon;
using NightPlanner.Domain.Sites;
using NightPlanner.Domain.Targets;

namespace NightPlanner.Api.Persistence.Configurations;

/// <summary>Maps data about the Moon to the database.</summary>
internal sealed class MoonHourConfiguration : IEntityTypeConfiguration<MoonHour>
{
    #region IEntityTypeConfiguration<MoonHour>
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<MoonHour> builder)
    {
        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                name: "ck_moon_hours_illumination",
                sql: FormattableString.Invariant($"illumination BETWEEN {Limits.PercentMin} AND {Limits.PercentMax}")
            );
            table.HasCheckConstraint(
                name: "ck_moon_hours_right_ascension",
                sql: FormattableString.Invariant($"right_ascension_deg >= 0 AND right_ascension_deg < {Target.FullCircleDeg}")
            );
            table.HasCheckConstraint(
                name: "ck_moon_hours_declination",
                sql: FormattableString.Invariant($"declination_deg BETWEEN {Target.MinDeclinationDeg} AND {Target.MaxDeclinationDeg}")
            );
        });
        builder.HasKey(m => m.Id);
        builder.HasIndex(m => new { m.SiteId, m.Start }).IsUnique();
        builder.HasOne<Site>().WithMany().HasForeignKey(m => m.SiteId).OnDelete(DeleteBehavior.Restrict);
    }
    #endregion
}