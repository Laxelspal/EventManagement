using Testcontainers.MsSql;

namespace EventManagement.Test.Fixture;

public class SqlServerFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _sqlContainer =   new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")
        .WithPassword("TestPassword@123")
        .Build();

    public string ConnectionString => _sqlContainer.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _sqlContainer.StartAsync();
    }

    public async Task DisposeAsync()
    {
        await _sqlContainer.StopAsync();
    }
}
