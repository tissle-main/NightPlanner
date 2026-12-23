using Testcontainers.PostgreSql;
using TUnit.Core.Interfaces;

namespace NightPlanner.Api.IntegrationTests.Infrastructure;

public sealed class PostgresContainer : IAsyncInitializer, IAsyncDisposable
{
    #region Instance
    private readonly PostgreSqlContainer container = new PostgreSqlBuilder("postgres:17-alpine").WithCommand("-c", "max_connections=500").Build();

    public string ConnectionString
    {
        get => this.container.GetConnectionString();
    }
    #endregion

    #region IAsyncInitializer
    public Task InitializeAsync()
    {
        //The raised max_connections is needed by tests with a database of their own: each has a connection pool, and together they need
        //more than the default 100 connections.
        return this.container.StartAsync();
    }
    #endregion

    #region IAsyncDisposable
    public ValueTask DisposeAsync()
    {
        return this.container.DisposeAsync();
    }
    #endregion
}