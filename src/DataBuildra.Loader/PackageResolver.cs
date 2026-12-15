using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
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

    public static PackageLock ResolveAndWriteLock(string projectRoot)
        => WriteLock(Path.GetFullPath(projectRoot), Resolve(projectRoot));

    /// <summary>Resolves local packages without writing to the caller's project.</summary>
    public static PackageLock Resolve(string projectRoot)
    {
        var root = Path.GetFullPath(projectRoot);
        var configPath = Path.Combine(root, "packages.yml");
        if (!File.Exists(configPath)) return new PackageLock(1, []);

        var config = ReadYaml(configPath);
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
            var path = ResolveLocalPath(root, request.Path!);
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
        if (!string.Equals(request.Source ?? "local", "local", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(request.Path))
            throw new BuildException("Only explicit local packages are supported; remote and Git sources are disabled.");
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
    public string Name { get; set; } = "";
    public string Version { get; set; } = "";
    public string? Source { get; set; }
    public string? Path { get; set; }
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
