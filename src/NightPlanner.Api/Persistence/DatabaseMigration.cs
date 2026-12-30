using Microsoft.EntityFrameworkCore;

namespace NightPlanner.Api.Persistence;

/// <summary>Updates the database at startup.</summary>
internal static class DatabaseMigration
{
    /// <summary>Applies the migrations that have not been applied yet.</summary>
    /// <param name="services">Services of the application.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Task that completes when the work is done.</returns>
    public static async Task MigrateDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync(cancellationToken);
    }
}