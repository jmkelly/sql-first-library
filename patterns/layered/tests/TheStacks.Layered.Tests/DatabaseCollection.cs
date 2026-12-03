using Xunit;

namespace TheStacks.Layered.Tests;

[CollectionDefinition("database", DisableParallelization = true)]
public sealed class DatabaseCollection : ICollectionFixture<SqliteFixture>
{
}
