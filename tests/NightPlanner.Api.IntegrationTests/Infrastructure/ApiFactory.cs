using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NightPlanner.Api.Infrastructure.Security;
using Npgsql;
using TUnit.Core.Interfaces;

namespace NightPlanner.Api.IntegrationTests.Infrastructure;

public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncInitializer
{
    #region Instance
    [ClassDataSource<PostgresContainer>(Shared = SharedType.PerTestSession)]
    public required PostgresContainer Postgres { get; init; }

    public string? Database { get; init; }
    public bool RunsJobs { get; init; }
    public TimeSpan RetryDelay { get; init; } = TimeSpan.Zero;
    public ILoggerProvider? Logs { get; init; }
    public TimeProvider? Time { get; init; }
    public string ImportsDirectory { get; } = Path.Combine(Path.GetTempPath(), $"nightplanner-tests-{Guid.NewGuid()}");

    private string ConnectionString
    {
        get
        {
            if(Database is null)
            {
                return Postgres.ConnectionString;
            }
            NpgsqlConnectionStringBuilder connection = new(Postgres.ConnectionString)
            {
                Database = Database,
            };
            return connection.ConnectionString;
        }
    }

    public HttpClient CreateAuthenticatedClient(string userId = "test-user", string role = Roles.Planner)
    {
        AccessToken token = Services.GetRequiredService<TokenIssuer>().Issue(userId, role);
        HttpClient client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(JwtBearerDefaults.AuthenticationScheme, token.Value);
        return client;
    }
    #endregion

    #region Base
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if(HasImports())
        {
            Directory.Delete(ImportsDirectory, recursive: true);
        }

        bool HasImports()
        {
            return disposing && Directory.Exists(ImportsDirectory);
        }
    }
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        //The shared factory uses the default database without the worker: jobs of one test would be run by another one.
        builder.UseSetting("ConnectionStrings:Default", ConnectionString);
        builder.UseSetting("Jobs:Enabled", RunsJobs.ToString());
        builder.UseSetting("Jobs:RetryDelay", RetryDelay.ToString());
        builder.UseSetting("Imports:Directory", ImportsDirectory);
        if(Logs is not null)
        {
            builder.ConfigureLogging(logging =>
            {
                logging.AddProvider(Logs);
            });
        }
        if(Time is not null)
        {
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton(Time);
            });
        }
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