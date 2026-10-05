namespace CampusConnect.Tests.Integration.Architecture;

using FluentAssertions;
using System.Reflection;
using Xunit;

/// <summary>
/// Mechanically enforces the Clean Architecture dependency rule. This turns an
/// architectural promise into a build failure rather than a code-review comment.
/// </summary>
public class CleanArchitectureTests
{
    /// <summary>Namespaces that must never appear in the Domain layer.</summary>
    private static readonly string[] ForbiddenInDomain =
    [
        "Microsoft.EntityFrameworkCore",
        "Microsoft.AspNetCore",
        "Microsoft.Extensions",
        "CampusConnect.Application",
        "CampusConnect.Infrastructure",
        "CampusConnect.Web",
        "AutoMapper",
        "Mapster",
        "Serilog",
        "FluentValidation"
    ];

    private static IEnumerable<Assembly> GetDomainAssemblies()
        => [typeof(Domain.Common.BaseEntity).Assembly];

    [Fact]
    public void Domain_Layer_Must_Not_Reference_Framework_Assemblies()
    {
        var offenders = new List<string>();

        foreach (var assembly in GetDomainAssemblies())
        {
            var referenced = assembly
                .GetReferencedAssemblies()
                .Select(a => a.Name ?? string.Empty);

            offenders.AddRange(
                referenced.Where(name =>
                    ForbiddenInDomain.Any(f => name.StartsWith(f, StringComparison.Ordinal))));
        }

        offenders.Should().BeEmpty(
            "the Domain layer must stay free of framework dependencies");
    }

    [Fact]
    public void Domain_Layer_Should_Not_Reference_Other_CampusConnect_Projects()
    {
        var assembly = typeof(Domain.Common.BaseEntity).Assembly;
        var referenced = assembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .Where(n => n.StartsWith("CampusConnect", StringComparison.Ordinal))
            .ToList();

        referenced.Should().BeEmpty(
            "dependencies must always point inward, never from Domain outward");
    }

    [Fact]
    public void Application_Layer_Should_Not_Reference_Ef_Core_Or_AspNetCore()
    {
        var assembly = typeof(Application.DependencyInjection).Assembly;
        var referenced = assembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .ToList();

        referenced.Should().NotContain(name =>
            name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal));

        referenced.Should().NotContain(name =>
            name.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal));
    }

    [Fact]
    public void Infrastructure_Must_Reference_Application_And_Domain()
    {
        var referenced = typeof(Infrastructure.DependencyInjection).Assembly
            .GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty);

        referenced.Should().Contain("CampusConnect.Application");
        referenced.Should().Contain("CampusConnect.Domain");
    }

    [Fact]
    public void Web_Layer_Must_Not_Be_Referenced_By_Any_Other_Layer()
    {
        var lowerLayerAssemblies = new[]
        {
            typeof(Domain.Common.BaseEntity).Assembly,
            typeof(Application.DependencyInjection).Assembly,
            typeof(Infrastructure.DependencyInjection).Assembly
        };

        var offenders = lowerLayerAssemblies
            .Where(a => a.GetReferencedAssemblies()
                .Any(r => r.Name == "CampusConnect.Web"))
            .Select(a => a.GetName().Name)
            .ToList();

        offenders.Should().BeEmpty(
            "the Web layer is the outermost layer and must never be depended upon");
    }
}
