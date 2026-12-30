using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Api.Persistence.Configurations;

/// <summary>Maps maintenance windows to the database.</summary>
internal sealed class MaintenanceWindowConfiguration : IEntityTypeConfiguration<MaintenanceWindow>
{
    #region IEntityTypeConfiguration<MaintenanceWindow>
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<MaintenanceWindow> builder)
    {
        builder.ToTable(table =>
        {
            table.HasCheckConstraint("ck_maintenance_windows_interval", "\"end\" > start");
        });
        builder.HasKey(w => w.Id);
        builder.Ignore(w => w.Interval);
        builder.HasIndex(w => new { w.TelescopeId, w.Start });
        builder.HasOne<Telescope>().WithMany().HasForeignKey(w => w.TelescopeId).OnDelete(DeleteBehavior.Restrict);
    }
    #endregion
}