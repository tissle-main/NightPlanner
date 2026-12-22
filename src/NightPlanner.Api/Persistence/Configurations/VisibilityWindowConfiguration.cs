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
        builder.ToTable(table =>
        {
            table.HasCheckConstraint("ck_visibility_windows_interval", "\"end\" > start");
        });
        builder.HasKey(w => w.Id);
        builder.Ignore(w => w.Interval);
        builder.HasIndex(w => new { w.NightId, w.TargetId });
        builder.HasOne<Target>().WithMany().HasForeignKey(w => w.TargetId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Night>().WithMany().HasForeignKey(w => w.NightId).OnDelete(DeleteBehavior.Restrict);
    }
    #endregion
}