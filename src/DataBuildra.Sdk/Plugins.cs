using System.Collections.Immutable;
using System.Text.RegularExpressions;

namespace DataBuildra.Sdk;

public static class PluginContract
{
    public static Version Version { get; } = new(1, 0);
}

public sealed record PluginDescriptor
{
    private static readonly Regex NamePattern = new("^[A-Za-z][A-Za-z0-9_.-]{0,63}$", RegexOptions.CultureInvariant);

    public PluginDescriptor(string name, string packageNamespace, Version apiVersion)
    {
        if (!NamePattern.IsMatch(name) || !NamePattern.IsMatch(packageNamespace))
            throw new ArgumentException("Plugin name and namespace must be safe identifiers.");
        if (apiVersion.Major != PluginContract.Version.Major)
            throw new ArgumentException("Plugin API major version is unsupported.");
        Name = name;
        Namespace = packageNamespace;
        ApiVersion = apiVersion;
    }

    public string Name { get; }
    public string Namespace { get; }
    public Version ApiVersion { get; }
}

public interface IDataBuildraPlugin
{
    PluginDescriptor Descriptor { get; }
    void Register(IPluginRegistry registry);
}

public interface IPluginRegistry
{
    void RegisterAdapter(string name, IAdapterFactory factory);
}

public sealed class PluginRegistry : IPluginRegistry
{
    private readonly Dictionary<string, IAdapterFactory> _adapters = new(StringComparer.OrdinalIgnoreCase);

    public ImmutableDictionary<string, IAdapterFactory> Adapters => _adapters.ToImmutableDictionary(StringComparer.OrdinalIgnoreCase);

    public void RegisterAdapter(string name, IAdapterFactory factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        if (string.IsNullOrWhiteSpace(name) || _adapters.ContainsKey(name))
            throw new InvalidOperationException("Plugin adapter registration must use a unique name.");
        _adapters.Add(name, factory);
    }
}
