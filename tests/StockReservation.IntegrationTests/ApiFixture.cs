using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StockReservation.Api.Data;
using Testcontainers.PostgreSql;

namespace StockReservation.IntegrationTests;

/// <summary>
/// Starts a throw-away PostgreSQL container, applies the migrations and hosts the API in memory.
/// One instance is shared by all tests in the "api" collection.
/// </summary>
public sealed class ApiFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18").Build();

    private WebApplicationFactory<Program>? _factory;

    public HttpClient CreateClient() =>
        (_factory ?? throw new InvalidOperationException("The fixture is not initialized.")).CreateClient();

    /// <summary>Runs a query or an update directly against the test database, bypassing the API.</summary>
    public async Task<T> QueryAsync<T>(Func<StockDbContext, Task<T>> action)
    {
        var factory = _factory ?? throw new InvalidOperationException("The fixture is not initialized.");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StockDbContext>();
        return await action(db);
    }

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync();

        // Environment variables override appsettings and user secrets, and Program.cs reads the
        // connection string while it builds the host, so this must be set before the host is created.
        Environment.SetEnvironmentVariable("ConnectionStrings__Default", _postgres.GetConnectionString());

        _factory = new WebApplicationFactory<Program>();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StockDbContext>();
        await db.Database.MigrateAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }

        await _postgres.DisposeAsync();
    }
}

[CollectionDefinition("api")]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>;
