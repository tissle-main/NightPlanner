using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Api.Persistence.Configurations;

/// <summary>Maps nights and installed instruments to the database.</summary>
internal sealed class NightConfiguration : IEntityTypeConfiguration<Night>
{
    #region IEntityTypeConfiguration<Night>
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<Night> builder)
    {
        builder.ToTable(table =>
        {
            table.HasCheckConstraint("ck_nights_interval", "\"end\" > start");
        });
        builder.HasKey(n => n.Id);
        builder.Ignore(n => n.Interval);
        builder.HasIndex(n => new { n.SiteId, n.Date }).IsUnique();
        builder.HasOne<Site>().WithMany().HasForeignKey(n => n.SiteId).OnDelete(DeleteBehavior.Restrict);
        builder.OwnsMany(n => n.Installations, installation =>
        {
            installation.ToTable("instrument_installations");
            installation.WithOwner().HasForeignKey("NightId");

            //The key makes an instrument installable on at most one telescope per night.
            installation.HasKey("NightId", nameof(InstrumentInstallation.InstrumentId));
            installation.HasOne<Telescope>().WithMany().HasForeignKey(i => i.TelescopeId).OnDelete(DeleteBehavior.Restrict);
            installation.HasOne<Instrument>().WithMany().HasForeignKey(i => i.InstrumentId).OnDelete(DeleteBehavior.Restrict);
        });
    }
    #endregion
}