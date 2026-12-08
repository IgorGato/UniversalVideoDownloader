using InfrastructureAssemblyMarker = UniversalVideoDownloader.Infrastructure.AssemblyMarker;

namespace UniversalVideoDownloader.IntegrationTests;

public sealed class ProjectCompositionTests
{
    [Fact]
    public void InfrastructureAssembly_CanBeLoaded()
    {
        var assembly = typeof(InfrastructureAssemblyMarker).Assembly;

        Assert.NotNull(assembly);
    }
}