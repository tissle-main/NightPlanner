using Microsoft.EntityFrameworkCore;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Api.Persistence;

internal sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    #region Instance
    public DbSet<Site> Sites
    {
        get => base.Set<Site>();
    }
    #endregion

    #region Base
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
    #endregion
}