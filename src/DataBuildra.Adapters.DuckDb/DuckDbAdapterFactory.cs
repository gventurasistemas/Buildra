using DataBuildra.Adapters.Abstractions;

namespace DataBuildra.Adapters.DuckDb;

public sealed class DuckDbAdapterFactory : IAdapterFactory
{
    public string Name => "duckdb";
    public IDataBuildraAdapter Create(AdapterFactoryOptions options) => new DuckDbAdapter(options.ConnectionString);
}
