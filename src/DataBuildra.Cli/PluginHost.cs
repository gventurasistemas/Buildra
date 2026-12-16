using DataBuildra.Adapters.Abstractions;
using DataBuildra.Adapters.DuckDb;
using DataBuildra.Adapters.PostgreSql;
using DataBuildra.Adapters.SqlServer;
using DataBuildra.Sdk;
using AdapterFactory = DataBuildra.Adapters.Abstractions.IAdapterFactory;

namespace DataBuildra.Cli;

/// <summary>Explicit host composition for built-in and opt-in plugin adapters.</summary>
public static class PluginHost
{
    public static AdapterRegistry CreateAdapterRegistry(IEnumerable<IDataBuildraPlugin>? plugins = null)
    {
        var factories = new List<AdapterFactory> { new SqlServerAdapterFactory(), new PostgreSqlAdapterFactory(), new DuckDbAdapterFactory() };
        var registry = new PluginRegistry();
        foreach (var plugin in plugins ?? []) registry.RegisterPlugin(plugin);
        factories.AddRange(registry.Adapters.Values);
        return new AdapterRegistry(factories);
    }
}
