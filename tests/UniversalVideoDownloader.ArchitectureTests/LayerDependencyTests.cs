using System.Reflection;

using ApplicationAssemblyMarker = UniversalVideoDownloader.Application.AssemblyMarker;
using ContractsAssemblyMarker = UniversalVideoDownloader.Contracts.AssemblyMarker;
using DomainAssemblyMarker = UniversalVideoDownloader.Domain.AssemblyMarker;
using InfrastructureAssemblyMarker = UniversalVideoDownloader.Infrastructure.AssemblyMarker;

namespace UniversalVideoDownloader.ArchitectureTests;

public sealed class LayerDependencyTests
{
    [Fact]
    public void Domain_DoesNotReferenceOtherProjectLayers()
    {
        AssertDoesNotReferenceProjectLayers(typeof(DomainAssemblyMarker).Assembly);
    }

    [Fact]
    public void Contracts_DoesNotReferenceOtherProjectLayers()
    {
        AssertDoesNotReferenceProjectLayers(typeof(ContractsAssemblyMarker).Assembly);
    }

    [Fact]
    public void Application_DoesNotReferenceOuterLayers()
    {
        var forbiddenLayers = new[]
        {
            "UniversalVideoDownloader.Api",
            "UniversalVideoDownloader.Infrastructure",
            "UniversalVideoDownloader.Web"
        };

        AssertDoesNotReference(typeof(ApplicationAssemblyMarker).Assembly, forbiddenLayers);
    }

    [Fact]
    public void Infrastructure_DoesNotReferencePresentationLayers()
    {
        var forbiddenLayers = new[]
        {
            "UniversalVideoDownloader.Api",
            "UniversalVideoDownloader.Web"
        };

        AssertDoesNotReference(typeof(InfrastructureAssemblyMarker).Assembly, forbiddenLayers);
    }

    private static void AssertDoesNotReferenceProjectLayers(Assembly assembly)
    {
        var referencedProjectLayers = assembly
            .GetReferencedAssemblies()
            .Select(reference => reference.Name)
            .Where(name => name is not null && name.StartsWith("UniversalVideoDownloader.", StringComparison.Ordinal))
            .ToArray();

        Assert.Empty(referencedProjectLayers);
    }

    private static void AssertDoesNotReference(Assembly assembly, IReadOnlyCollection<string> forbiddenLayers)
    {
        var referencedLayers = assembly
            .GetReferencedAssemblies()
            .Select(reference => reference.Name)
            .Where(name => name is not null && forbiddenLayers.Contains(name, StringComparer.Ordinal))
            .ToArray();

        Assert.Empty(referencedLayers);
    }
}