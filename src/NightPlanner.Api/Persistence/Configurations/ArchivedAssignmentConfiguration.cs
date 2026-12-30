using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NightPlanner.Domain.Archive;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Api.Persistence.Configurations;

/// <summary>Maps archived observations to the database.</summary>
internal sealed class ArchivedAssignmentConfiguration : IEntityTypeConfiguration<ArchivedAssignment>
{
    #region IEntityTypeConfiguration<ArchivedAssignment>
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<ArchivedAssignment> builder)
    {
        builder.ToTable("archived_assignments", table =>
        {
            table.HasCheckConstraint("ck_archived_assignments_interval", "\"end\" > start");
        });

        //The key keeps a block in the archive at most once, however often a file is imported.
        builder.HasKey(a => a.ObservationBlockId);
        builder.Property(a => a.ObservationBlockId).ValueGeneratedNever();

        //An import reads the archive in the order of both indexes; the report uses the first one.
        builder.HasIndex(a => new { a.TelescopeId, a.Start });
        builder.HasIndex(a => new { a.InstrumentId, a.Start });
        builder.HasOne<ObservationBlock>().WithMany().HasForeignKey(a => a.ObservationBlockId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Telescope>().WithMany().HasForeignKey(a => a.TelescopeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Instrument>().WithMany().HasForeignKey(a => a.InstrumentId).OnDelete(DeleteBehavior.Restrict);
    }
    #endregion
}