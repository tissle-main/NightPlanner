using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using NightPlanner.Api.Infrastructure.Security;
using TUnit.Core.Interfaces;

namespace NightPlanner.Api.IntegrationTests.Infrastructure;

public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncInitializer
{
    #region Instance
    [ClassDataSource<PostgresContainer>(Shared = SharedType.PerTestSession)]
    public required PostgresContainer Postgres { get; init; }

    public HttpClient CreateAuthenticatedClient(string userId = "test-user", string role = Roles.Planner)
    {
        AccessToken token = Services.GetRequiredService<TokenIssuer>().Issue(userId, role);
        HttpClient client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(JwtBearerDefaults.AuthenticationScheme, token.Value);
        return client;
    }
    #endregion

    #region Base
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", Postgres.ConnectionString);
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Auth:DemoUsersEnabled", "true");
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