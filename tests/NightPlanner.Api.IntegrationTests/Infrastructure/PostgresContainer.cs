using Testcontainers.PostgreSql;
using TUnit.Core.Interfaces;

namespace NightPlanner.Api.IntegrationTests.Infrastructure;

public sealed class PostgresContainer : IAsyncInitializer, IAsyncDisposable
{
    #region Instance
    private readonly PostgreSqlContainer container = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public string ConnectionString
    {
        get => this.container.GetConnectionString();
    }
    #endregion

    #region IAsyncInitializer
    public Task InitializeAsync()
    {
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