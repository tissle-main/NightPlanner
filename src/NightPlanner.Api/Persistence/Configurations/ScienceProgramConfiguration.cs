using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.Programs;

namespace NightPlanner.Api.Persistence.Configurations;

internal sealed class ScienceProgramConfiguration : IEntityTypeConfiguration<ScienceProgram>
{
    #region Static
    public const string QuotaConstraint = "ck_programs_quota";
    #endregion

    #region IEntityTypeConfiguration<ScienceProgram>
    public void Configure(EntityTypeBuilder<ScienceProgram> builder)
    {
        builder.ToTable("programs", static table =>
        {
            table.HasCheckConstraint("ck_programs_minutes", "allocated_minutes >= 0 AND used_minutes >= 0 AND reserved_minutes >= 0");
            table.HasCheckConstraint(QuotaConstraint, "used_minutes + reserved_minutes <= allocated_minutes");
        });
        builder.HasKey(static p => p.Id);
        builder.Property(static p => p.Name).HasMaxLength(Limits.NameMaxLength);
        builder.HasIndex(static p => p.Name).IsUnique();
        builder.Property(static p => p.Category).HasConversion<string>().HasMaxLength(ColumnLengths.ProgramCategory);
        builder.Property(static p => p.PrincipalInvestigatorId).HasMaxLength(Limits.IdentifierMaxLength);
        builder.HasIndex(static p => p.PrincipalInvestigatorId);
    }
    #endregion
}