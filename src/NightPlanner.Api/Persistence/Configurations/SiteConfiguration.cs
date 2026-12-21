using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Api.Persistence.Configurations;

internal sealed class SiteConfiguration : IEntityTypeConfiguration<Site>
{
    #region IEntityTypeConfiguration<Site>
    public void Configure(EntityTypeBuilder<Site> builder)
    {
        builder.HasKey(static s => s.Id);
        builder.Property(static s => s.Name).HasMaxLength(Limits.NameMaxLength);
        builder.HasIndex(static s => s.Name).IsUnique();
        builder.Property(static s => s.TimeZoneId).HasMaxLength(Limits.IdentifierMaxLength);
    }
    #endregion
}