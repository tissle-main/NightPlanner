using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.Targets;

namespace NightPlanner.Api.Persistence.Configurations;

internal sealed class VisibilityWindowConfiguration : IEntityTypeConfiguration<VisibilityWindow>
{
    #region IEntityTypeConfiguration<VisibilityWindow>
    public void Configure(EntityTypeBuilder<VisibilityWindow> builder)
    {
        builder.ToTable(static table =>
        {
            table.HasCheckConstraint("ck_visibility_windows_interval", "\"end\" > start");
        });
        builder.HasKey(static w => w.Id);
        builder.Ignore(static w => w.Interval);
        builder.HasIndex(static w => new { w.NightId, w.TargetId });
        builder.HasOne<Target>().WithMany().HasForeignKey(static w => w.TargetId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Night>().WithMany().HasForeignKey(static w => w.NightId).OnDelete(DeleteBehavior.Restrict);
    }
    #endregion
}