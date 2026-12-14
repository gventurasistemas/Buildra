using DataBuildra.Adapters.Abstractions;

namespace DataBuildra.Adapters.PostgreSql;

public sealed class PostgreSqlAdapterFactory : IAdapterFactory
{
    public string Name => "postgres";
    public IDataBuildraAdapter Create(AdapterFactoryOptions options) => new PostgreSqlAdapter(options.ConnectionString);
}
