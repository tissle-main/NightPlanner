using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using TUnit.Core.Interfaces;

namespace NightPlanner.Api.IntegrationTests.Infrastructure;

public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncInitializer
{
    #region Instance
    [ClassDataSource<PostgresContainer>(Shared = SharedType.PerTestSession)]
    public required PostgresContainer Postgres { get; init; }
    #endregion

    #region Base
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", Postgres.ConnectionString);
        builder.UseSetting("Database:MigrateOnStartup", "true");
    }
    #endregion

    #region IAsyncInitializer
    public Task InitializeAsync()
    {
        //Starts the host once, so migrations are applied before any test runs.
        _ = base.Server;
        return Task.CompletedTask;
    }
    #endregion
}