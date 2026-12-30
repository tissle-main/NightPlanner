using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NightPlanner.Domain.Common;

namespace NightPlanner.Api.Persistence.Configurations;

/// <summary>Maps stored responses to the database.</summary>
internal sealed class IdempotencyRecordConfiguration : IEntityTypeConfiguration<IdempotencyRecord>
{
    #region IEntityTypeConfiguration<IdempotencyRecord>
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<IdempotencyRecord> builder)
    {
        builder.ToTable("idempotency_records");
        builder.HasKey(r => new { r.UserId, r.Key });
        builder.Property(r => r.UserId).HasMaxLength(Limits.IdentifierMaxLength);
        builder.Property(r => r.Key).HasMaxLength(IdempotencyRecord.KeyMaxLength);
        builder.Property(r => r.Request).HasMaxLength(IdempotencyRecord.RequestMaxLength);
        builder.Property(r => r.Response).HasColumnType("jsonb");
    }
    #endregion
}