using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Planning.Rules;

namespace NightPlanner.Api.Persistence.Configurations;

/// <summary>Maps unplanned blocks to the database.</summary>
internal sealed class UnscheduledPlanBlockConfiguration : IEntityTypeConfiguration<UnscheduledPlanBlock>
{
    #region IEntityTypeConfiguration<UnscheduledPlanBlock>
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<UnscheduledPlanBlock> builder)
    {
        builder.ToTable("unscheduled_plan_blocks");
        builder.HasKey(u => new { u.PlanId, u.ObservationBlockId });
        builder.Property(u => u.Reason).HasMaxLength(UnscheduledReasons.MaxLength);
        builder.HasOne<NightPlan>().WithMany().HasForeignKey(u => u.PlanId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<ObservationBlock>().WithMany().HasForeignKey(u => u.ObservationBlockId).OnDelete(DeleteBehavior.Restrict);
    }
    #endregion
}