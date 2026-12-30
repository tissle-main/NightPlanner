using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.Programs;
using NightPlanner.Domain.Series;

namespace NightPlanner.Api.Persistence.Configurations;

/// <summary>Maps notifications to the database.</summary>
internal sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    #region IEntityTypeConfiguration<Notification>
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("notifications");
        builder.HasKey(n => n.Id);
        builder.Property(n => n.RecipientId).HasMaxLength(Limits.IdentifierMaxLength);
        builder.Property(n => n.Kind).HasConversion<string>().HasMaxLength(ColumnLengths.EnumName);
        builder.Property(n => n.Message).HasMaxLength(Notification.MessageMaxLength);
        builder.HasOne<ScienceProgram>().WithMany().HasForeignKey(n => n.ProgramId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CadenceSeries>().WithMany().HasForeignKey(n => n.SeriesId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(n => new { n.RecipientId, n.Id });
    }
    #endregion
}