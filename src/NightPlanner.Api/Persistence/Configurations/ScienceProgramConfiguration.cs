using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.Programs;

namespace NightPlanner.Api.Persistence.Configurations;

/// <summary>Maps science programs to the database.</summary>
internal sealed class ScienceProgramConfiguration : IEntityTypeConfiguration<ScienceProgram>
{
    #region Static
    /// <summary>Name of the constraint that keeps the used and reserved time within the quota.</summary>
    public const string QuotaConstraint = "ck_programs_quota";
    #endregion

    #region IEntityTypeConfiguration<ScienceProgram>
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<ScienceProgram> builder)
    {
        builder.ToTable("programs", table =>
        {
            table.HasCheckConstraint("ck_programs_minutes", "allocated_minutes >= 0 AND used_minutes >= 0 AND reserved_minutes >= 0");
            table.HasCheckConstraint(QuotaConstraint, "used_minutes + reserved_minutes <= allocated_minutes");
        });
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Name).HasMaxLength(Limits.NameMaxLength);
        builder.HasIndex(p => p.Name).IsUnique();
        builder.Property(p => p.Category).HasConversion<string>().HasMaxLength(ColumnLengths.ProgramCategory);
        builder.Property(p => p.PrincipalInvestigatorId).HasMaxLength(Limits.IdentifierMaxLength);
        builder.HasIndex(p => p.PrincipalInvestigatorId);
    }
    #endregion
}