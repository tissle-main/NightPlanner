using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Api.Persistence.Configurations;

/// <summary>Maps instruments and their compatibility to the database.</summary>
internal sealed class InstrumentConfiguration : IEntityTypeConfiguration<Instrument>
{
    #region IEntityTypeConfiguration<Instrument>
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<Instrument> builder)
    {
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Name).HasMaxLength(Limits.NameMaxLength);
        builder.HasIndex(i => i.Name).IsUnique();
        builder.PrimitiveCollection(i => i.Capabilities).ElementType().HasMaxLength(Capabilities.NameMaxLength);
        builder.HasOne<Site>().WithMany().HasForeignKey(i => i.SiteId).OnDelete(DeleteBehavior.Restrict);
        builder.OwnsMany(i => i.Compatibilities, compatibility =>
        {
            compatibility.ToTable("instrument_compatibilities");
            compatibility.WithOwner().HasForeignKey("InstrumentId");
            compatibility.HasKey("InstrumentId", nameof(InstrumentCompatibility.TelescopeId));
            compatibility.HasOne<Telescope>().WithMany().HasForeignKey(c => c.TelescopeId).OnDelete(DeleteBehavior.Restrict);
        });
    }
    #endregion
}