using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Api.Persistence.Configurations;

internal sealed class InstrumentConfiguration : IEntityTypeConfiguration<Instrument>
{
    #region IEntityTypeConfiguration<Instrument>
    public void Configure(EntityTypeBuilder<Instrument> builder)
    {
        builder.HasKey(static i => i.Id);
        builder.Property(static i => i.Name).HasMaxLength(Limits.NameMaxLength);
        builder.HasIndex(static i => i.Name).IsUnique();
        builder.PrimitiveCollection(static i => i.Capabilities).ElementType().HasMaxLength(Capabilities.NameMaxLength);
        builder.HasOne<Site>().WithMany().HasForeignKey(static i => i.SiteId).OnDelete(DeleteBehavior.Restrict);
        builder.OwnsMany(static i => i.Compatibilities, static compatibility =>
        {
            compatibility.ToTable("instrument_compatibilities");
            compatibility.WithOwner().HasForeignKey("InstrumentId");
            compatibility.HasKey("InstrumentId", nameof(InstrumentCompatibility.TelescopeId));
            compatibility.HasOne<Telescope>().WithMany().HasForeignKey(static c => c.TelescopeId).OnDelete(DeleteBehavior.Restrict);
        });
    }
    #endregion
}