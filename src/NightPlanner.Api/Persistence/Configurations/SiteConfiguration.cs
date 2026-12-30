using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Api.Persistence.Configurations;

/// <summary>Maps sites to the database.</summary>
internal sealed class SiteConfiguration : IEntityTypeConfiguration<Site>
{
    #region IEntityTypeConfiguration<Site>
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<Site> builder)
    {
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Name).HasMaxLength(Limits.NameMaxLength);
        builder.HasIndex(s => s.Name).IsUnique();
        builder.Property(s => s.TimeZoneId).HasMaxLength(Limits.IdentifierMaxLength);
    }
    #endregion
}