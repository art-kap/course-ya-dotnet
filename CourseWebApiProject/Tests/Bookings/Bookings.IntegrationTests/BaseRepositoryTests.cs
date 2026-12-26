using Bookings.Infrastructure.Persistence;

namespace Bookings.IntegrationTests;

public abstract class BaseRepositoryTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private readonly PostgreSqlFixture _fixture = fixture;

    public AppDbContext CreateContext() => _fixture.CreateContext();

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await _fixture.ResetDatabaseAsync();
}
