using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Programs;

namespace NightPlanner.Api.Persistence.Configurations;

/// <summary>Maps the audit log to the database.</summary>
internal sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    #region IEntityTypeConfiguration<AuditEntry>
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<AuditEntry> builder)
    {
        builder.ToTable("audit_entries");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.UserId).HasMaxLength(Limits.IdentifierMaxLength);
        builder.Property(e => e.Action).HasConversion<string>().HasMaxLength(ColumnLengths.EnumName);
        builder.Property(e => e.Details).HasColumnType("jsonb");
        builder.HasOne<ScienceProgram>().WithMany().HasForeignKey(e => e.ProgramId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ObservationBlock>().WithMany().HasForeignKey(e => e.ObservationBlockId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ObservationBlock>().WithMany().HasForeignKey(e => e.CauseBlockId).OnDelete(DeleteBehavior.Restrict);

        //In the order of the log, one index for each filter.
        builder.HasIndex(e => new { e.OccurredAt, e.Id });
        builder.HasIndex(e => new { e.ProgramId, e.OccurredAt, e.Id });
        builder.HasIndex(e => new { e.UserId, e.OccurredAt, e.Id });
    }
    #endregion
}