using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Api.Persistence.Configurations;

/// <summary>Maps telescopes to the database.</summary>
internal sealed class TelescopeConfiguration : IEntityTypeConfiguration<Telescope>
{
    #region IEntityTypeConfiguration<Telescope>
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<Telescope> builder)
    {
        builder.ToTable(table =>
        {
            table.HasCheckConstraint("ck_telescopes_change_over", "change_over_minutes >= 0");
            table.HasCheckConstraint("ck_telescopes_slew_rate", "slew_rate_deg_per_min > 0");
            table.HasCheckConstraint("ck_telescopes_settle", "settle_minutes >= 0");
            table.HasCheckConstraint(
                name: "ck_telescopes_ports",
                sql: FormattableString.Invariant($"ports BETWEEN {Telescope.MinPorts} AND {Telescope.MaxPorts}")
            );
        });
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Name).HasMaxLength(Limits.NameMaxLength);
        builder.HasIndex(t => new { t.SiteId, t.Name }).IsUnique();
        builder.HasOne<Site>().WithMany().HasForeignKey(t => t.SiteId).OnDelete(DeleteBehavior.Restrict);
    }
    #endregion
}