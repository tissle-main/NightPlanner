using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Api.Persistence.Configurations;

internal sealed class NightPlanConfiguration : IEntityTypeConfiguration<NightPlan>
{
    #region Static
    public const string PublishedPlanIndex = "ux_night_plans_published_night";
    #endregion

    #region IEntityTypeConfiguration<NightPlan>
    public void Configure(EntityTypeBuilder<NightPlan> builder)
    {
        builder.HasKey(static p => p.Id);
        builder.Property(static p => p.Id).ValueGeneratedNever();
        builder.Property(static p => p.Status).HasConversion<string>().HasMaxLength(ColumnLengths.EnumName);
        builder.HasOne<Night>().WithMany().HasForeignKey(static p => p.NightId).OnDelete(DeleteBehavior.Restrict);

        //A night belongs to one site, so this is "at most one published plan per (site, night)".
        IndexBuilder<NightPlan> publishedIndex = builder.HasIndex(static p => p.NightId, PublishedPlanIndex);
        publishedIndex.IsUnique().HasFilter($"status = '{nameof(NightPlanStatus.Published)}'").HasDatabaseName(PublishedPlanIndex);
        builder.HasIndex(static p => p.NightId);
        builder.OwnsMany(static p => p.Assignments, static assignment =>
        {
            assignment.ToTable("assignments", static table =>
            {
                table.HasCheckConstraint("ck_assignments_interval", "\"end\" > start");
            });
            assignment.WithOwner().HasForeignKey("PlanId");
            assignment.HasKey(static a => a.Id);
            assignment.Ignore(static a => a.Interval);
            assignment.HasIndex("PlanId", nameof(Assignment.ObservationBlockId)).IsUnique();
            assignment.HasIndex(static a => new { a.TelescopeId, a.Start });
            assignment.HasOne<ObservationBlock>().WithMany().HasForeignKey(static a => a.ObservationBlockId).OnDelete(DeleteBehavior.Restrict);
            assignment.HasOne<Telescope>().WithMany().HasForeignKey(static a => a.TelescopeId).OnDelete(DeleteBehavior.Restrict);
            assignment.HasOne<Instrument>().WithMany().HasForeignKey(static a => a.InstrumentId).OnDelete(DeleteBehavior.Restrict);
        });
    }
    #endregion
}