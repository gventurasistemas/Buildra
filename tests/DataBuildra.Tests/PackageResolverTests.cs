using DataBuildra.Core;
using DataBuildra.Adapters.Abstractions;
using DataBuildra.Loader;
using DataBuildra.Sdk;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using Xunit;

namespace DataBuildra.Tests;

public sealed class PackageResolverTests
{
    [Fact]
    public void RejectsDbtPackageDeclarationInsteadOfReportingFalseSuccess()
    {
        using var fixture = new PackageFixture();
        fixture.WriteConfig("packages:\n  - package: dbt-labs/dbt_utils\n    version: 1.3.0\n");

        var error = Assert.Throws<BuildException>(() => PackageResolver.Resolve(fixture.Root));

        Assert.Contains("using 'package:'", error.Message, StringComparison.Ordinal);
    }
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
    public void RejectsRemotePackageWithoutHttpsAndHashPin()
    {
        using var fixture = new PackageFixture();
        fixture.WriteConfig("allowlist: [remote]\npackages:\n  - {name: remote, version: 1.0.0, source: remote, url: http://example.invalid/package.zip}\n");
        var error = Assert.Throws<BuildException>(() => PackageResolver.Resolve(fixture.Root));
        Assert.Equal("Remote packages require an HTTPS URL and a SHA-256 pin.", error.Message);
    }

    [Fact]
    public void ResolvesPinnedRemotePackageThroughControlledTransport()
    {
        using var fixture = new PackageFixture();
        var archive = PackageFixture.CreateArchive("remote", "acme.remote", "1.0.0");
        var hash = Convert.ToHexString(SHA256.HashData(archive));
        fixture.WriteConfig($"allowlist: [remote]\npackages:\n  - {{name: remote, version: 1.0.0, source: remote, url: https://packages.example/remote.zip, sha256: {hash}}}\n");
        using var client = new HttpClient(new StubHandler(archive));

        var result = PackageResolver.Resolve(fixture.Root, client);

        var package = Assert.Single(result.Packages);
        Assert.Equal("acme.remote", package.Namespace);
        Assert.True(File.Exists(Path.Combine(fixture.Root, "target", "packages", "remote", "1.0.0", "databuildra.package.json")));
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

    [Fact]
    public void PluginRegistryRegistersVersionedPluginOnlyWhenExplicitlyRequested()
    {
        var registry = new PluginRegistry();
        registry.RegisterPlugin(new Plugin(new PluginDescriptor("demo_plugin", "demo", PluginContract.Version)));
        Assert.Equal("demo_plugin", Assert.Single(registry.Plugins).Name);
        Assert.Contains("demo_adapter", registry.Adapters.Keys);
        Assert.Throws<InvalidOperationException>(() => registry.RegisterPlugin(new Plugin(new PluginDescriptor("demo_plugin", "demo", PluginContract.Version))));
    }

    private sealed class Factory : DataBuildra.Adapters.Abstractions.IAdapterFactory
    {
        public string Name => "factory";
        public IDataBuildraAdapter Create(AdapterFactoryOptions options) => throw new NotSupportedException();
    }

    private sealed class Plugin(PluginDescriptor descriptor) : IDataBuildraPlugin
    {
        public PluginDescriptor Descriptor => descriptor;
        public void Register(IPluginRegistry registry) => registry.RegisterAdapter("demo_adapter", new Factory());
    }

    private sealed class StubHandler(byte[] payload) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(payload) });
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
        public static byte[] CreateArchive(string name, string packageNamespace, string version)
        {
            using var stream = new MemoryStream();
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
            {
                var manifest = zip.CreateEntry("databuildra.package.json");
                using var writer = new StreamWriter(manifest.Open());
                writer.Write($"{{\"name\":\"{name}\",\"namespace\":\"{packageNamespace}\",\"version\":\"{version}\",\"dependencies\":[]}}");
            }
            return stream.ToArray();
        }
        public void Dispose() => _root.Delete(true);
    }
}
