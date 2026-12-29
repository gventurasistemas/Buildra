using System.Collections.Immutable;
using DataBuildra.Core;

namespace DataBuildra.Adapters.Abstractions;

public static class AdapterContract
{
    public static Version Version { get; } = new(1, 0);
}

public sealed record AdapterRelation
{
    public AdapterRelation(string schema, string name, string? database = null)
    {
        Schema = Identifier.Require(schema);
        Name = Identifier.Require(name);
        Database = database is null ? null : Identifier.Require(database);
    }

    public string Schema { get; }
    public string Name { get; }
    public string? Database { get; }
}

public sealed record AdapterColumn
{
    public AdapterColumn(string name, string dataType, bool isNullable)
    {
        Name = Identifier.Require(name);
        DataType = string.IsNullOrWhiteSpace(dataType)
            ? throw new ArgumentException("A column data type is required.", nameof(dataType))
            : dataType;
        IsNullable = isNullable;
    }

    public string Name { get; }
    public string DataType { get; }
    public bool IsNullable { get; }
}

public enum CatalogRelationKind
{
    Table,
    View
}

public sealed record CatalogRelation(AdapterRelation Relation, CatalogRelationKind Kind, ImmutableArray<AdapterColumn> Columns);

public sealed record AdapterParameter
{
    public AdapterParameter(string name, object? value)
    {
        Name = Identifier.Require(name);
        Value = value;
    }

    public string Name { get; }
    public object? Value { get; }
}

public sealed record AdapterCommand
{
    public AdapterCommand(string sql, ImmutableArray<AdapterParameter> parameters)
    {
        Sql = string.IsNullOrWhiteSpace(sql) ? throw new ArgumentException("SQL is required.", nameof(sql)) : sql;
        Parameters = parameters;
    }

    public string Sql { get; }
    public ImmutableArray<AdapterParameter> Parameters { get; }
}

public sealed record AdapterCommandResult(long? AffectedRows);

public sealed record AdapterRow(ImmutableDictionary<string, object?> Values)
{
    public static AdapterRow Empty { get; } = new(ImmutableDictionary<string, object?>.Empty);
}

public interface IAdapterDialect
{
    string Name { get; }
    string QuoteIdentifier(string identifier);
    string RenderRelation(AdapterRelation relation);
}

public interface IDataBuildraAdapter
{
    string Name { get; }
    Version ContractVersion { get; }
    AdapterCapabilities Capabilities { get; }
    IAdapterDialect Dialect { get; }
    ValueTask<IAdapterSession> OpenSessionAsync(CancellationToken cancellationToken);
}

public interface IAdapterSession : IAsyncDisposable
{
    ValueTask<AdapterCommandResult> ExecuteAsync(AdapterCommand command, CancellationToken cancellationToken);
    ValueTask<ImmutableArray<AdapterRow>> QueryAsync(AdapterCommand command, CancellationToken cancellationToken);
    ValueTask<CatalogRelation?> GetRelationAsync(AdapterRelation relation, CancellationToken cancellationToken);
    ValueTask<IAdapterTransaction> BeginTransactionAsync(CancellationToken cancellationToken);
}

public interface IAdapterTransaction : IAsyncDisposable
{
    ValueTask CommitAsync(CancellationToken cancellationToken);
    ValueTask RollbackAsync(CancellationToken cancellationToken);
}
