using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Api.Persistence.Configurations;

internal sealed class NightConfiguration : IEntityTypeConfiguration<Night>
{
    #region IEntityTypeConfiguration<Night>
    public void Configure(EntityTypeBuilder<Night> builder)
    {
        builder.ToTable(static table =>
        {
            table.HasCheckConstraint("ck_nights_interval", "\"end\" > start");
        });
        builder.HasKey(static n => n.Id);
        builder.Ignore(static n => n.Interval);
        builder.HasIndex(static n => new { n.SiteId, n.Date }).IsUnique();
        builder.HasOne<Site>().WithMany().HasForeignKey(static n => n.SiteId).OnDelete(DeleteBehavior.Restrict);
        builder.OwnsMany(static n => n.Installations, static installation =>
        {
            installation.ToTable("instrument_installations");
            installation.WithOwner().HasForeignKey("NightId");

            //The key makes an instrument installable on at most one telescope per night (rule I11).
            installation.HasKey("NightId", nameof(InstrumentInstallation.InstrumentId));
            installation.HasOne<Telescope>().WithMany().HasForeignKey(static i => i.TelescopeId).OnDelete(DeleteBehavior.Restrict);
            installation.HasOne<Instrument>().WithMany().HasForeignKey(static i => i.InstrumentId).OnDelete(DeleteBehavior.Restrict);
        });
    }
    #endregion
}