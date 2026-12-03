using Microsoft.Data.Sqlite;

namespace TheStacks.Layered.Infrastructure.Persistence;

/// <summary>
/// The local SQLite database used by the layered pattern. The default file is
/// data/StacksLayered.db beside the running app; configuration can point at a
/// different file (the tests use a temporary one).
/// </summary>
public sealed class SqliteDatabase
{
    public const string FileName = "StacksLayered.db";

    public SqliteDatabase(string connectionString)
    {
        ConnectionString = connectionString;
    }

    public string ConnectionString { get; }

    public static string DefaultConnectionString =>
        CreateConnectionString(Path.Combine(AppContext.BaseDirectory, "data", FileName));

    public static string CreateConnectionString(string databasePath) =>
        new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = true
        }.ToString();
}
