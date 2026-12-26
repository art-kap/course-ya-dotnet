using Auth.Domain.Entities;
using Auth.Infrastructure.Persistence;

namespace Auth.IntegrationTests;

public abstract class BaseRepositoryTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private readonly PostgreSqlFixture _fixture = fixture;

    public AppDbContext CreateContext() => _fixture.CreateContext();

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await _fixture.ResetDatabaseAsync();

    protected User GetTestUser()
    {
        return User.Create("user", "", UserRole.User);
    }

    protected User GetTestAdmin()
    {
        return User.Create("admin", "", UserRole.Admin);
    }
}
