using DomainAssemblyMarker = UniversalVideoDownloader.Domain.AssemblyMarker;

namespace UniversalVideoDownloader.UnitTests;

public sealed class FoundationTests
{
    [Fact]
    public void DomainAssembly_HasExpectedName()
    {
        var assemblyName = typeof(DomainAssemblyMarker).Assembly.GetName().Name;

        Assert.Equal("UniversalVideoDownloader.Domain", assemblyName);
    }
}