using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Api.Persistence.Configurations;

/// <summary>Maps plans and their assignments to the database.</summary>
internal sealed class NightPlanConfiguration : IEntityTypeConfiguration<NightPlan>
{
    #region Static
    /// <summary>Name of the index that allows only one published plan per night.</summary>
    public const string PublishedPlanIndex = "ux_night_plans_published_night";
    #endregion

    #region IEntityTypeConfiguration<NightPlan>
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<NightPlan> builder)
    {
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(ColumnLengths.EnumName);
        builder.Property(p => p.Strategy).HasMaxLength(NightPlan.StrategyMaxLength);
        builder.HasOne<Night>().WithMany().HasForeignKey(p => p.NightId).OnDelete(DeleteBehavior.Restrict);

        //A night belongs to one site, so this is "at most one published plan per (site, night)".
        IndexBuilder<NightPlan> publishedIndex = builder.HasIndex(p => p.NightId, PublishedPlanIndex);
        publishedIndex.IsUnique().HasFilter($"status = '{nameof(NightPlanStatus.Published)}'").HasDatabaseName(PublishedPlanIndex);
        builder.HasIndex(p => p.NightId);
        builder.OwnsMany(p => p.Assignments, assignment =>
        {
            assignment.ToTable("assignments", table =>
            {
                table.HasCheckConstraint("ck_assignments_interval", "\"end\" > start");
            });
            assignment.WithOwner().HasForeignKey("PlanId");
            assignment.HasKey(a => a.Id);
            assignment.Ignore(a => a.Interval);
            assignment.HasIndex("PlanId", nameof(Assignment.ObservationBlockId)).IsUnique();
            assignment.HasIndex(a => new { a.TelescopeId, a.Start });
            assignment.HasOne<ObservationBlock>().WithMany().HasForeignKey(a => a.ObservationBlockId).OnDelete(DeleteBehavior.Restrict);
            assignment.HasOne<Telescope>().WithMany().HasForeignKey(a => a.TelescopeId).OnDelete(DeleteBehavior.Restrict);
            assignment.HasOne<Instrument>().WithMany().HasForeignKey(a => a.InstrumentId).OnDelete(DeleteBehavior.Restrict);
        });
    }
    #endregion
}