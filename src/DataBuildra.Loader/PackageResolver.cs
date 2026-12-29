using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.IO.Compression;
using System.Net.Http;
using DataBuildra.Core;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace DataBuildra.Loader;

public sealed record ResolvedPackage(string Name, string Namespace, string Version, string RelativePath, string Sha256);
public sealed record PackageLock(int LockVersion, IReadOnlyList<ResolvedPackage> Packages);

public static class PackageResolver
{
    private const string ManifestName = "databuildra.package.json";
    private const string LockName = "packages.lock.json";
    private static readonly Regex PackageNamePattern = new("^[A-Za-z][A-Za-z0-9_.-]{0,63}$", RegexOptions.CultureInvariant);
    private static readonly JsonSerializerOptions ManifestJsonOptions = new() { PropertyNameCaseInsensitive = true };
    private static readonly JsonSerializerOptions LockJsonOptions = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };

    public static PackageLock ResolveAndWriteLock(string projectRoot)
        => WriteLock(Path.GetFullPath(projectRoot), Resolve(projectRoot));

    /// <summary>Resolves allowlisted local packages and explicitly pinned HTTPS archives.</summary>
    public static PackageLock Resolve(string projectRoot)
        => Resolve(projectRoot, null);

    public static PackageLock Resolve(string projectRoot, HttpClient? httpClient)
    {
        var root = Path.GetFullPath(projectRoot);
        var configPath = Path.Combine(root, "packages.yml");
        if (!File.Exists(configPath)) return new PackageLock(1, []);

        var config = ReadYaml(configPath);
        if (config.Packages.Any(request => !string.IsNullOrWhiteSpace(request.Package)))
            throw new BuildException("dbt packages.yml declarations using 'package:' require a verified local package or an explicit supported remote pin; dependency was not silently ignored.");
        var allowlist = config.Allowlist.ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (allowlist.Count != config.Allowlist.Count || allowlist.Any(name => !PackageNamePattern.IsMatch(name)))
            throw new BuildException("Package allowlist contains an invalid or duplicate name.");

        if (config.Packages.Any(request => !PackageNamePattern.IsMatch(request.Name))
            || config.Packages.Select(request => request.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != config.Packages.Count)
            throw new BuildException("Each package must have a unique valid name.");
        var requests = config.Packages.ToDictionary(request => request.Name, StringComparer.OrdinalIgnoreCase);
        if (requests.Values.Any(request => !allowlist.Contains(request.Name)))
            throw new BuildException("Each package must have a unique allowlisted name.");

        var manifests = new Dictionary<string, PackageManifest>(StringComparer.OrdinalIgnoreCase);
        var resolved = new Dictionary<string, ResolvedPackage>(StringComparer.OrdinalIgnoreCase);
        foreach (var request in requests.Values)
        {
            ValidateRequest(request);
            var path = string.Equals(request.Source ?? "local", "remote", StringComparison.OrdinalIgnoreCase)
                ? DownloadRemote(root, request, httpClient ?? Http)
                : ResolveLocalPath(root, request.Path!);
            var manifest = ReadManifest(Path.Combine(path, ManifestName));
            if (!string.Equals(request.Name, manifest.Name, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(request.Version, manifest.Version, StringComparison.Ordinal))
                throw new BuildException("Package request does not match its manifest.");
            if (!PackageNamePattern.IsMatch(manifest.Namespace))
                throw new BuildException("Package namespace is invalid.");
            manifests.Add(manifest.Name, manifest);
            var relativePath = Path.GetRelativePath(root, path).Replace('\\', '/');
            resolved.Add(manifest.Name, new(manifest.Name, manifest.Namespace, manifest.Version, relativePath, DirectoryHash(path)));
        }

        if (resolved.Values.Select(package => package.Namespace).Distinct(StringComparer.OrdinalIgnoreCase).Count() != resolved.Count)
            throw new BuildException("Package namespaces must be unique.");
        ValidateDependencies(manifests);
        return new PackageLock(1, resolved.Values.OrderBy(package => package.Name, StringComparer.Ordinal).ToArray());
    }

    private static PackageConfig ReadYaml(string path)
    {
        try
        {
            var text = File.ReadAllText(path);
            if (text.Length > 1_048_576) throw new BuildException("Package configuration is oversized.");
            return new DeserializerBuilder().WithNamingConvention(UnderscoredNamingConvention.Instance).WithDuplicateKeyChecking().Build()
                .Deserialize<PackageConfig>(text) ?? new PackageConfig();
        }
        catch (YamlDotNet.Core.YamlException) { throw new BuildException("Invalid YAML: packages.yml"); }
    }

    private static PackageManifest ReadManifest(string path)
    {
        if (!File.Exists(path) || new FileInfo(path).Length > 65_536) throw new BuildException("Package manifest is missing or oversized.");
        try
        {
            var manifest = JsonSerializer.Deserialize<PackageManifest>(File.ReadAllText(path), ManifestJsonOptions);
            if (manifest is null || !PackageNamePattern.IsMatch(manifest.Name) || !Version.TryParse(manifest.Version, out _))
                throw new BuildException("Package manifest is invalid.");
            return manifest;
        }
        catch (JsonException) { throw new BuildException("Package manifest is invalid."); }
    }

    private static void ValidateRequest(PackageRequest request)
    {
        if (!PackageNamePattern.IsMatch(request.Name) || !Version.TryParse(request.Version, out _))
            throw new BuildException("Package request requires a valid name and fixed version.");
        var source = request.Source ?? "local";
        if (string.Equals(source, "local", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(request.Path)) throw new BuildException("Local packages require path.");
            return;
        }
        if (!string.Equals(source, "remote", StringComparison.OrdinalIgnoreCase)
            || !Uri.TryCreate(request.Url, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || !Regex.IsMatch(request.Sha256 ?? "", "^[0-9a-fA-F]{64}$"))
            throw new BuildException("Remote packages require an HTTPS URL and a SHA-256 pin.");
    }

    private static string DownloadRemote(string root, PackageRequest request, HttpClient httpClient)
    {
        var uri = new Uri(request.Url!, UriKind.Absolute);
        var packageRoot = Path.Combine(root, "target", "packages", request.Name, request.Version);
        Directory.CreateDirectory(packageRoot);
        var archive = Path.Combine(Path.GetTempPath(), $"databuildra-package-{Guid.NewGuid():N}.zip");
        try
        {
            using var response = httpClient.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult();
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength is > 16 * 1024 * 1024) throw new BuildException("Remote package exceeds the 16 MiB limit.");
            using (var input = response.Content.ReadAsStreamAsync().GetAwaiter().GetResult())
            using (var output = File.Create(archive))
            {
                input.CopyToAsync(new LimitedWriteStream(output, 16 * 1024 * 1024)).GetAwaiter().GetResult();
            }
            var actual = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(archive)));
            if (!actual.Equals(request.Sha256, StringComparison.OrdinalIgnoreCase)) throw new BuildException("Remote package hash does not match its pin.");
            ExtractArchive(archive, packageRoot);
            return packageRoot;
        }
        catch (HttpRequestException ex) { throw new BuildException($"Remote package download failed: {ex.Message}"); }
        finally { if (File.Exists(archive)) File.Delete(archive); }
    }

    private static void ExtractArchive(string archive, string destination)
    {
        using var zip = ZipFile.OpenRead(archive);
        foreach (var entry in zip.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name)) continue;
            var path = Path.GetFullPath(Path.Combine(destination, entry.FullName));
            var boundary = destination.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!path.StartsWith(boundary, StringComparison.OrdinalIgnoreCase)) throw new BuildException("Remote package contains an unsafe archive path.");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            entry.ExtractToFile(path, true);
        }
    }

    private sealed class LimitedWriteStream(Stream inner, long maximum) : Stream
    {
        private long _written;
        public override bool CanRead => false; public override bool CanSeek => false; public override bool CanWrite => true;
        public override long Length => _written; public override long Position { get => _written; set => throw new NotSupportedException(); }
        public override void Flush() => inner.Flush(); public override Task FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) { Ensure(count); inner.Write(buffer, offset, count); }
        public override void Write(ReadOnlySpan<byte> buffer) { Ensure(buffer.Length); inner.Write(buffer); }
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) { Ensure(count); return inner.WriteAsync(buffer, offset, count, cancellationToken); }
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) { Ensure(buffer.Length); return inner.WriteAsync(buffer, cancellationToken); }
        private void Ensure(int count) { if (count > maximum - _written) throw new BuildException("Remote package exceeds the 16 MiB limit."); _written += count; }
    }

    private static string ResolveLocalPath(string root, string relativePath)
    {
        if (Path.IsPathRooted(relativePath)) throw new BuildException("Package paths must be relative to the project.");
        var path = Path.GetFullPath(Path.Combine(root, relativePath));
        if (!path.StartsWith(root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            || !Directory.Exists(path) || new DirectoryInfo(path).Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new BuildException("Package path escapes the project or is unavailable.");
        return path;
    }

    private static void ValidateDependencies(IReadOnlyDictionary<string, PackageManifest> manifests)
    {
        var state = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in manifests.Keys.OrderBy(name => name, StringComparer.Ordinal)) Visit(name);
        return;

        void Visit(string name)
        {
            if (state.TryGetValue(name, out var current))
            {
                if (current == 1) throw new BuildException("Package dependency cycle detected.");
                return;
            }
            state[name] = 1;
            foreach (var dependency in manifests[name].Dependencies ?? [])
            {
                if (!manifests.TryGetValue(dependency.Name, out var target) || !string.Equals(target.Version, dependency.Version, StringComparison.Ordinal))
                    throw new BuildException("Package dependency is missing or has a conflicting version.");
                Visit(target.Name);
            }
            state[name] = 2;
        }
    }

    private static string DirectoryHash(string root)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var path in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).OrderBy(path => path, StringComparer.Ordinal))
        {
            var file = new FileInfo(path);
            if (file.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new BuildException("Package cannot contain linked files.");
            var relative = Path.GetRelativePath(root, path).Replace('\\', '/');
            hash.AppendData(Encoding.UTF8.GetBytes(relative));
            hash.AppendData([0]);
            hash.AppendData(File.ReadAllBytes(path));
            hash.AppendData([0]);
        }
        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }

    private static PackageLock WriteLock(string root, PackageLock packageLock)
    {
        var path = Path.Combine(root, LockName);
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(packageLock, LockJsonOptions));
        File.Move(temporary, path, true);
        return packageLock;
    }
}

public sealed class PackageConfig
{
    public List<string> Allowlist { get; set; } = [];
    public List<PackageRequest> Packages { get; set; } = [];
}

public sealed class PackageRequest
{
    public string? Package { get; set; }
    public string Name { get; set; } = "";
    public string Version { get; set; } = "";
    public string? Source { get; set; }
    public string? Path { get; set; }
    public string? Url { get; set; }
    public string? Sha256 { get; set; }
}

public sealed class PackageManifest
{
    public string Name { get; set; } = "";
    public string Namespace { get; set; } = "";
    public string Version { get; set; } = "";
    public List<PackageDependency>? Dependencies { get; set; }
}

public sealed class PackageDependency
{
    public string Name { get; set; } = "";
    public string Version { get; set; } = "";
}
