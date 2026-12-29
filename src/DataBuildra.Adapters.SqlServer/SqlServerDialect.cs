using DataBuildra.Adapters.Abstractions;
using DataBuildra.Core;

namespace DataBuildra.Adapters.SqlServer;

public sealed class SqlServerDialect : IAdapterDialect
{
    public string Name => "sqlserver";
    public string QuoteIdentifier(string identifier) => $"[{Identifier.Require(identifier)}]";
    public string RenderRelation(AdapterRelation relation) => relation.Database is null ? $"{QuoteIdentifier(relation.Schema)}.{QuoteIdentifier(relation.Name)}" : $"{QuoteIdentifier(relation.Database)}.{QuoteIdentifier(relation.Schema)}.{QuoteIdentifier(relation.Name)}";
}
