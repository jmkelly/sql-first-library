using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace TheStacks.EventSourcing.Tests;

public sealed class StacksWebFactory : WebApplicationFactory<Program>
{
    private readonly string _connectionString;

    public StacksWebFactory(string connectionString)
    {
        _connectionString = connectionString;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:StacksEventSourcing"] = _connectionString
            });
        });
    }
}
