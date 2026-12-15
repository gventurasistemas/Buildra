using DataBuildra.Adapters.Abstractions;

namespace DataBuildra.Adapters.SqlServer;

public sealed class SqlServerAdapterFactory : IAdapterFactory
{
    public string Name => "sqlserver";
    public IDataBuildraAdapter Create(AdapterFactoryOptions options) => new SqlServerAdapter(options.ConnectionString, options.TimeoutSeconds, options.TrustServerCertificate);
}
