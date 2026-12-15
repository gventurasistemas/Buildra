using DataBuildra.Core;

namespace DataBuildra.Adapters.Abstractions;

public sealed record AdapterFactoryOptions(string ConnectionString, int TimeoutSeconds, bool TrustServerCertificate = false)
{
    public string ConnectionString { get; } = string.IsNullOrWhiteSpace(ConnectionString) ? throw new BuildException("An adapter connection string is required.") : ConnectionString;
    public int TimeoutSeconds { get; } = TimeoutSeconds is >= 1 and <= 3600 ? TimeoutSeconds : throw new BuildException("Adapter timeout must be between 1 and 3600 seconds.");
}

public interface IAdapterFactory
{
    string Name { get; }
    IDataBuildraAdapter Create(AdapterFactoryOptions options);
}

/// <summary>Host-composed, deterministic registry. Provider projects own their factories.</summary>
public sealed class AdapterRegistry
{
    private readonly IReadOnlyDictionary<string, IAdapterFactory> factories;

    public AdapterRegistry(IEnumerable<IAdapterFactory> factories)
    {
        ArgumentNullException.ThrowIfNull(factories);
        var registered = new Dictionary<string, IAdapterFactory>(StringComparer.OrdinalIgnoreCase);
        foreach (var factory in factories)
        {
            ArgumentNullException.ThrowIfNull(factory);
            var name = Identifier.Require(factory.Name);
            if (!registered.TryAdd(name, factory)) throw new BuildException($"Adapter factory is already registered: {name}.");
        }
        this.factories = registered;
    }

    public IReadOnlyCollection<string> Names => factories.Keys.OrderBy(static name => name, StringComparer.Ordinal).ToArray();

    public IDataBuildraAdapter Create(string name, AdapterFactoryOptions options)
    {
        var normalized = Identifier.Require(name);
        if (!factories.TryGetValue(normalized, out var factory)) throw new BuildException($"Adapter is not registered: {normalized}.");
        return factory.Create(options) ?? throw new BuildException($"Adapter factory returned no adapter: {normalized}.");
    }
}
