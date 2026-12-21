using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Api.Persistence.Configurations;

internal sealed class TelescopeConfiguration : IEntityTypeConfiguration<Telescope>
{
    #region IEntityTypeConfiguration<Telescope>
    public void Configure(EntityTypeBuilder<Telescope> builder)
    {
        builder.ToTable(static table =>
        {
            table.HasCheckConstraint("ck_telescopes_change_over", "change_over_minutes >= 0");
            table.HasCheckConstraint("ck_telescopes_slew_rate", "slew_rate_deg_per_min > 0");
            table.HasCheckConstraint("ck_telescopes_settle", "settle_minutes >= 0");
            table.HasCheckConstraint("ck_telescopes_ports", FormattableString.Invariant($"ports BETWEEN {Telescope.MinPorts} AND {Telescope.MaxPorts}"));
        });
        builder.HasKey(static t => t.Id);
        builder.Property(static t => t.Name).HasMaxLength(Limits.NameMaxLength);
        builder.HasIndex(static t => new { t.SiteId, t.Name }).IsUnique();
        builder.HasOne<Site>().WithMany().HasForeignKey(static t => t.SiteId).OnDelete(DeleteBehavior.Restrict);
    }
    #endregion
}