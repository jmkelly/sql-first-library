namespace TheStacks.EfCore.Web.Data;

/// <summary>
/// Resolves the SQLite database file. Tests and other hosts can override the
/// location with <c>ConnectionStrings:StacksEfCore</c>; normal runs keep a
/// persistent file under the app's App_Data directory.
/// </summary>
public sealed class DatabaseHost
{
    public DatabaseHost(IConfiguration configuration, IHostEnvironment environment)
    {
        var configured = configuration.GetConnectionString(DatabaseInitializer.DatabaseName);
        if (!string.IsNullOrWhiteSpace(configured))
        {
            ConnectionString = configured;
            DatabasePath = string.Empty;
            return;
        }

        var dataDirectory = Path.Combine(environment.ContentRootPath, "App_Data");
        Directory.CreateDirectory(dataDirectory);

        DatabasePath = Path.Combine(
            dataDirectory,
            $"{DatabaseInitializer.DatabaseName}.db");
        ConnectionString = $"Data Source={DatabasePath};Foreign Keys=True";
    }

    public string ConnectionString { get; }

    public string DatabasePath { get; }
}
