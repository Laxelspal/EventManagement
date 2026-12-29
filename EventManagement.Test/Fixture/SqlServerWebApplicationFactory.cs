using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace EventManagement.Test.Fixture;

public class SqlServerWebApplicationFactory(string connectionString) : WebApplicationFactory<Program>
{

    public readonly string ConnectionString = connectionString;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((context, config) =>
        {
            // Override the connection string for testing
            var configuration = config.Build();
            configuration["ConnectionStrings:DefaultConnection"] = ConnectionString;
        });
    }
}
