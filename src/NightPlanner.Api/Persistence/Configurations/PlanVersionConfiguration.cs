using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Api.Persistence.Configurations;

/// <summary>Maps versions of plans to the database.</summary>
internal sealed class PlanVersionConfiguration : IEntityTypeConfiguration<PlanVersion>
{
    #region Static
    /// <summary>Name of the key column that refers to the number of a version.</summary>
    private const string VersionNumber = "VersionNumber";
    #endregion

    #region IEntityTypeConfiguration<PlanVersion>
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<PlanVersion> builder)
    {
        builder.ToTable("plan_versions", table =>
        {
            table.HasCheckConstraint("ck_plan_versions_number", "number >= 1");
            table.HasCheckConstraint(
                name: "ck_plan_versions_restored_number",
                sql: $"(cause = '{nameof(PlanVersionCause.Rollback)}') = (restored_number IS NOT NULL) AND restored_number < number"
            );
        });
        builder.HasKey(v => new { v.PlanId, v.Number });
        builder.Property(v => v.Number).ValueGeneratedNever();
        builder.Property(v => v.Cause).HasConversion<string>().HasMaxLength(ColumnLengths.EnumName);
        builder.Property(v => v.AuthorId).HasMaxLength(Limits.IdentifierMaxLength);
        builder.HasOne<NightPlan>().WithMany().HasForeignKey(v => v.PlanId).OnDelete(DeleteBehavior.Cascade);
        builder.OwnsMany(v => v.Assignments, assignment =>
        {
            assignment.ToTable("plan_version_assignments", table =>
            {
                table.HasCheckConstraint("ck_plan_version_assignments_interval", "\"end\" > start");
            });
            assignment.WithOwner().HasForeignKey(nameof(PlanVersion.PlanId), VersionNumber);
            assignment.HasKey(nameof(PlanVersion.PlanId), VersionNumber, nameof(PlanVersionAssignment.ObservationBlockId));
            assignment.Property(a => a.ObservationBlockId).ValueGeneratedNever();
            assignment.HasOne<ObservationBlock>().WithMany().HasForeignKey(a => a.ObservationBlockId).OnDelete(DeleteBehavior.Restrict);
            assignment.HasOne<Telescope>().WithMany().HasForeignKey(a => a.TelescopeId).OnDelete(DeleteBehavior.Restrict);
            assignment.HasOne<Instrument>().WithMany().HasForeignKey(a => a.InstrumentId).OnDelete(DeleteBehavior.Restrict);
        });
    }
    #endregion
}