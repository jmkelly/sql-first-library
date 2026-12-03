using Microsoft.Data.Sqlite;

namespace TheStacks.Testing;

/// <summary>
/// A disposable SQLite database file for one test run. No server, no container.
/// </summary>
public sealed class SqliteFixture : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        "the-stacks-tests",
        Guid.NewGuid().ToString("N"));

    public SqliteFixture()
    {
        Directory.CreateDirectory(_directory);
        ConnectionString = $"Data Source={Path.Combine(_directory, "library.db")}";
    }

    public string ConnectionString { get; }

    public string DirectoryPath => _directory;

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
            // A test process still holding the file must not fail the run.
        }
    }
}
