using System.Collections.Immutable;
using DataBuildra.Adapters.Abstractions;
using DataBuildra.Core;

namespace DataBuildra.Adapters.PostgreSql;

public sealed partial class PostgreSqlAdapter
{
    public async Task ReplaceSeedAsync(string name, IReadOnlyList<string> headers, IReadOnlyList<string> types, IAsyncEnumerable<IReadOnlyList<string>> rows, string schema, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name); ArgumentNullException.ThrowIfNull(headers); ArgumentNullException.ThrowIfNull(types); ArgumentNullException.ThrowIfNull(rows);
        schema = Identifier.Require(schema); name = Identifier.Require(name);
        if (headers.Count == 0 || headers.Count != types.Count) throw new BuildException("Seed headers and types are invalid.");
        var columns = headers.Select(Identifier.Require).ToArray(); var sqlTypes = types.Select(MapType).ToArray();
        await using var session = await OpenSessionAsync(cancellationToken); var relation = new AdapterRelation(schema, name); var target = Dialect.RenderRelation(relation);
        await session.ExecuteAsync(new AdapterCommand($"CREATE SCHEMA IF NOT EXISTS {Q(schema)}", ImmutableArray<AdapterParameter>.Empty), cancellationToken);
        var existing = await session.GetRelationAsync(relation, cancellationToken);
        if (existing is null) await session.ExecuteAsync(new AdapterCommand($"CREATE TABLE {target} ({string.Join(", ", columns.Select((column, i) => $"{Q(column)} {sqlTypes[i]}"))})", ImmutableArray<AdapterParameter>.Empty), cancellationToken);
        else if (existing.Kind != CatalogRelationKind.Table || !existing.Columns.Select(column => column.Name).SequenceEqual(columns, StringComparer.OrdinalIgnoreCase)) throw new BuildException("Seed schema differs from the existing target relation.");
        await using var transaction = await session.BeginTransactionAsync(cancellationToken);
        try
        {
            await session.ExecuteAsync(new AdapterCommand($"DELETE FROM {target}", ImmutableArray<AdapterParameter>.Empty), cancellationToken);
            var names = string.Join(", ", columns.Select(Q)); const int batchSize = 256; var batch = new List<IReadOnlyList<string>>(batchSize);
            await foreach (var row in rows.WithCancellation(cancellationToken)) { if (row.Count != columns.Length) throw new BuildException("Seed CSV row has an invalid column count."); batch.Add(row); if (batch.Count == batchSize) { await InsertBatch(session, target, names, batch, sqlTypes, cancellationToken); batch.Clear(); } }
            if (batch.Count > 0) await InsertBatch(session, target, names, batch, sqlTypes, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch { await transaction.RollbackAsync(cancellationToken); throw; }
    }

    private static async Task InsertBatch(IAdapterSession session, string target, string names, List<IReadOnlyList<string>> rows, string[] types, CancellationToken token)
    {
        var values = new string[rows.Count]; var parameters = ImmutableArray.CreateBuilder<AdapterParameter>();
        for (var r = 0; r < rows.Count; r++) { var placeholders = new string[rows[r].Count]; for (var c = 0; c < placeholders.Length; c++) { var p = $"p{r}_{c}"; placeholders[c] = $"@{p}::{types[c]}"; parameters.Add(new AdapterParameter(p, string.IsNullOrEmpty(rows[r][c]) ? null : rows[r][c])); } values[r] = $"({string.Join(", ", placeholders)})"; }
        await session.ExecuteAsync(new AdapterCommand($"INSERT INTO {target} ({names}) VALUES {string.Join(", ", values)}", parameters.ToImmutable()), token);
    }

    private static string MapType(string type) => type.ToUpperInvariant() switch { "DOUBLE" => "double precision", "BIGINT" => "bigint", "BOOLEAN" => "boolean", "TIMESTAMPTZ" => "timestamptz", _ => "text" };
}
