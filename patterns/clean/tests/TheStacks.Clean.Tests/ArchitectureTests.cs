using System.Reflection;
using TheStacks.Clean.Application.UseCases;
using TheStacks.Clean.Domain;

namespace TheStacks.Clean.Tests;

/// <summary>
/// The dependency rule is executable: the inner assemblies must not reference
/// EF Core, ASP.NET Core, or either database client. The outer layers may.
/// </summary>
public sealed class ArchitectureTests
{
    private static readonly string[] ForbiddenPrefixes =
    [
        "Microsoft.EntityFrameworkCore",
        "Microsoft.AspNetCore",
        "Microsoft.Data.SqlClient",
        "Microsoft.Data.Sqlite",
        "System.Data.SqlClient"
    ];

    [Theory]
    [InlineData(typeof(Book))]
    [InlineData(typeof(GetBooks))]
    public void InnerLayers_DoNotReferenceFrameworksOrDatabaseClients(Type marker)
    {
        var references = marker.Assembly
            .GetReferencedAssemblies()
            .Select(reference => reference.Name ?? string.Empty)
            .ToArray();

        Assert.DoesNotContain(
            references,
            name => ForbiddenPrefixes.Any(prefix =>
                name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void Domain_DoesNotReferenceOuterLayers()
    {
        var references = ReferencedNames(typeof(Book).Assembly);

        Assert.DoesNotContain("TheStacks.Clean.Application", references);
        Assert.DoesNotContain("TheStacks.Clean.Infrastructure", references);
        Assert.DoesNotContain("TheStacks.Clean.Web", references);
    }

    [Fact]
    public void Application_DoesNotReferenceAdapters()
    {
        var references = ReferencedNames(typeof(GetBooks).Assembly);

        Assert.Contains("TheStacks.Clean.Domain", references);
        Assert.DoesNotContain("TheStacks.Clean.Infrastructure", references);
        Assert.DoesNotContain("TheStacks.Clean.Web", references);
    }

    private static string[] ReferencedNames(Assembly assembly) =>
        assembly
            .GetReferencedAssemblies()
            .Select(reference => reference.Name ?? string.Empty)
            .ToArray();
}
