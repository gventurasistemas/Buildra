using DataBuildra.Core;
using DataBuildra.Loader;
using DataBuildra.Sdk;
using Xunit;

namespace DataBuildra.Tests;

public sealed class PackageResolverTests
{
    [Fact]
    public void ResolvesAllowlistedPackagesIntoDeterministicLockfile()
    {
        using var fixture = new PackageFixture();
        fixture.Add("metrics", "acme.metrics", "1.2.3");
        fixture.WriteConfig("""
            allowlist: [metrics]
            packages:
              - {name: metrics, version: 1.2.3, path: packages/metrics}
            """);

        var first = PackageResolver.ResolveAndWriteLock(fixture.Root);
        var second = PackageResolver.ResolveAndWriteLock(fixture.Root);

        var package = Assert.Single(first.Packages);
        Assert.Equal("acme.metrics", package.Namespace);
        Assert.Equal(package.Sha256, Assert.Single(second.Packages).Sha256);
        Assert.Contains("\"lockVersion\": 1", File.ReadAllText(Path.Combine(fixture.Root, "packages.lock.json")), StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsTraversalAndUnallowlistedPackage()
    {
        using var fixture = new PackageFixture();
        fixture.WriteConfig("""
            allowlist: [evil]
            packages:
              - {name: evil, version: 1.0.0, path: ../outside}
            """);
        Assert.Throws<BuildException>(() => PackageResolver.ResolveAndWriteLock(fixture.Root));
    }

    [Fact]
    public void RejectsNamespaceConflictVersionConflictAndCycle()
    {
        using var fixture = new PackageFixture();
        fixture.Add("a", "same", "1.0.0", "b", "1.0.0");
        fixture.Add("b", "same", "1.0.0");
        fixture.WriteConfig("""
            allowlist: [a, b]
            packages:
              - {name: a, version: 1.0.0, path: packages/a}
              - {name: b, version: 1.0.0, path: packages/b}
            """);
        Assert.Throws<BuildException>(() => PackageResolver.ResolveAndWriteLock(fixture.Root));

        fixture.Add("b", "other", "1.0.0", "a", "2.0.0");
        Assert.Throws<BuildException>(() => PackageResolver.ResolveAndWriteLock(fixture.Root));
    }

    [Fact]
    public void RejectsDependencyCycle()
    {
        using var fixture = new PackageFixture();
        fixture.Add("a", "acme.a", "1.0.0", "b", "1.0.0");
        fixture.Add("b", "acme.b", "1.0.0", "a", "1.0.0");
        fixture.WriteConfig("""
            allowlist: [a, b]
            packages:
              - {name: a, version: 1.0.0, path: packages/a}
              - {name: b, version: 1.0.0, path: packages/b}
            """);
        Assert.Throws<BuildException>(() => PackageResolver.ResolveAndWriteLock(fixture.Root));
    }

    [Fact]
    public void PluginRegistryRequiresCompatibleExplicitUniqueRegistration()
    {
        var registry = new PluginRegistry();
        registry.RegisterAdapter("demo", new Factory());
        Assert.Single(registry.Adapters);
        Assert.Throws<InvalidOperationException>(() => registry.RegisterAdapter("demo", new Factory()));
        Assert.Throws<ArgumentException>(() => new PluginDescriptor("demo", "demo", new Version(2, 0)));
    }

    private sealed class Factory : IAdapterFactory
    {
        public ValueTask<AdapterCapabilities> GetCapabilitiesAsync(string adapter, CancellationToken cancellationToken) => ValueTask.FromResult(new AdapterCapabilities(false, false, false, false, false, false, false, false));
    }

    private sealed class PackageFixture : IDisposable
    {
        private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("databuildra-packages-");
        public string Root => _root.FullName;
        public void WriteConfig(string yaml) => File.WriteAllText(Path.Combine(Root, "packages.yml"), yaml);
        public void Add(string name, string packageNamespace, string version, string? dependencyName = null, string? dependencyVersion = null)
        {
            var directory = Directory.CreateDirectory(Path.Combine(Root, "packages", name));
            var dependencies = dependencyName is null ? "[]" : $"[{{\"name\":\"{dependencyName}\",\"version\":\"{dependencyVersion}\"}}]";
            File.WriteAllText(Path.Combine(directory.FullName, "databuildra.package.json"), $"{{\"name\":\"{name}\",\"namespace\":\"{packageNamespace}\",\"version\":\"{version}\",\"dependencies\":{dependencies}}}");
            File.WriteAllText(Path.Combine(directory.FullName, "macro.sql"), "SELECT 1");
        }
        public void Dispose() => _root.Delete(true);
    }
}
