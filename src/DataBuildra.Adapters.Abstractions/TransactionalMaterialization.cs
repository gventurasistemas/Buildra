using System.Collections.Immutable;
using DataBuildra.Core;

namespace DataBuildra.Adapters.Abstractions;

/// <summary>Shared ANSI-like safe table/incremental path for adapters whose dialect supports transactional DDL.</summary>
public static class TransactionalMaterialization
{
    public static async Task MaterializeAsync(IDataBuildraAdapter adapter, CompiledModel model, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(adapter); ArgumentNullException.ThrowIfNull(model);
        if (model.Model.Materialization == Materialization.Ephemeral) return;
        await using var session = await adapter.OpenSessionAsync(cancellationToken);
        var relation = new AdapterRelation(model.Model.Relation.Schema, model.Model.Relation.Name);
        var target = adapter.Dialect.RenderRelation(relation);
        await session.ExecuteAsync(Command($"CREATE SCHEMA IF NOT EXISTS {adapter.Dialect.QuoteIdentifier(relation.Schema)}"), cancellationToken);
        if (model.Model.Materialization == Materialization.View)
        {
            await session.ExecuteAsync(Command($"CREATE OR REPLACE VIEW {target} AS {model.Sql}"), cancellationToken);
            return;
        }
        if (model.Model.Materialization is not (Materialization.Table or Materialization.Incremental)) throw new BuildException("Unsupported materialization.");
        await using var transaction = await session.BeginTransactionAsync(cancellationToken);
        try
        {
            var current = await session.GetRelationAsync(relation, cancellationToken);
            if (current is not null && current.Kind != CatalogRelationKind.Table) throw new BuildException("A table materialization cannot replace a view.");
            var suffix = Guid.NewGuid().ToString("N")[..12];
            var stagingName = Identifier.Require($"{relation.Name}__dbr_{suffix}");
            var stagingRelation = new AdapterRelation(relation.Schema, stagingName);
            var staging = adapter.Dialect.RenderRelation(stagingRelation);
            await session.ExecuteAsync(Command($"CREATE TABLE {staging} AS {model.Sql}"), cancellationToken);
            if (current is null || model.Model.Materialization == Materialization.Table || model.Model.Incremental?.FullRefresh == true)
            {
                await PromoteAsync(session, adapter.Dialect, relation, stagingRelation, current is not null, cancellationToken);
            }
            else
            {
                var source = await session.GetRelationAsync(stagingRelation, cancellationToken) ?? throw new BuildException("Staging relation was not created.");
                var columns = CompatibleColumns(current, source);
                await ApplyIncrementalAsync(session, adapter.Dialect, relation, stagingRelation, columns, model.Model.Incremental ?? IncrementalConfig.Append, cancellationToken);
                await session.ExecuteAsync(Command($"DROP TABLE {staging}"), cancellationToken);
            }
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private static async Task PromoteAsync(IAdapterSession session, IAdapterDialect dialect, AdapterRelation targetRelation, AdapterRelation stagingRelation, bool targetExists, CancellationToken cancellationToken)
    {
        var target = dialect.RenderRelation(targetRelation); var staging = dialect.RenderRelation(stagingRelation);
        if (!targetExists) { await session.ExecuteAsync(Command($"ALTER TABLE {staging} RENAME TO {dialect.QuoteIdentifier(targetRelation.Name)}"), cancellationToken); return; }
        var backupPrefix = targetRelation.Name[..Math.Min(targetRelation.Name.Length, 108)];
        var backupCandidate = $"{backupPrefix}__bak_{Guid.NewGuid():N}";
        var backupName = Identifier.Require(backupCandidate[..Math.Min(127, backupCandidate.Length)]);
        var backup = new AdapterRelation(targetRelation.Schema, backupName);
        await session.ExecuteAsync(Command($"ALTER TABLE {target} RENAME TO {dialect.QuoteIdentifier(backup.Name)}; ALTER TABLE {staging} RENAME TO {dialect.QuoteIdentifier(targetRelation.Name)}; DROP TABLE {dialect.RenderRelation(backup)}"), cancellationToken);
    }

    private static async Task ApplyIncrementalAsync(IAdapterSession session, IAdapterDialect dialect, AdapterRelation targetRelation, AdapterRelation stagingRelation, ImmutableArray<string> columns, IncrementalConfig config, CancellationToken cancellationToken)
    {
        var target = dialect.RenderRelation(targetRelation); var staging = dialect.RenderRelation(stagingRelation);
        var names = string.Join(", ", columns.Select(dialect.QuoteIdentifier));
        if (config.Strategy == IncrementalStrategy.Append)
        {
            await session.ExecuteAsync(Command($"INSERT INTO {target} ({names}) SELECT {names} FROM {staging}"), cancellationToken); return;
        }
        ValidateKeys(columns, config.UniqueKey);
        var keys = config.UniqueKey.Select(dialect.QuoteIdentifier).ToArray();
        var join = string.Join(" AND ", keys.Select(key => $"target.{key} = source.{key}"));
        var nullCheck = string.Join(" OR ", keys.Select(key => $"{key} IS NULL"));
        var group = string.Join(", ", keys);
        var duplicate = await session.QueryAsync(Command($"SELECT 1 FROM {staging} WHERE {nullCheck} UNION ALL SELECT 1 FROM (SELECT 1 FROM {staging} GROUP BY {group} HAVING COUNT(*) > 1) AS duplicate_key LIMIT 1"), cancellationToken);
        if (!duplicate.IsEmpty) throw new BuildException("Incremental unique_key cannot contain nulls or duplicates.");
        if (config.Strategy == IncrementalStrategy.Upsert)
        {
            var updates = columns.Except(config.UniqueKey, StringComparer.OrdinalIgnoreCase).Select(dialect.QuoteIdentifier).ToArray();
            if (updates.Length > 0) await session.ExecuteAsync(Command($"UPDATE {target} AS target SET {string.Join(", ", updates.Select(column => $"{column} = source.{column}"))} FROM {staging} AS source WHERE {join}"), cancellationToken);
            await session.ExecuteAsync(Command($"INSERT INTO {target} ({names}) SELECT {names} FROM {staging} AS source WHERE NOT EXISTS (SELECT 1 FROM {target} AS target WHERE {join})"), cancellationToken);
            return;
        }
        await session.ExecuteAsync(Command($"DELETE FROM {target} AS target USING {staging} AS source WHERE {join}; INSERT INTO {target} ({names}) SELECT {names} FROM {staging}"), cancellationToken);
    }

    private static ImmutableArray<string> CompatibleColumns(CatalogRelation target, CatalogRelation staging)
    {
        var stagingNames = staging.Columns.Select(column => column.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var targetNames = target.Columns.Select(column => column.Name).ToImmutableArray();
        if (targetNames.IsEmpty || targetNames.Length != staging.Columns.Length || targetNames.Any(name => !stagingNames.Contains(name))) throw new BuildException("Schema change is not supported for incremental materialization.");
        return targetNames;
    }
    private static void ValidateKeys(ImmutableArray<string> columns, IReadOnlyList<string> keys)
    {
        if (keys.Count == 0 || keys.Any(string.IsNullOrWhiteSpace) || keys.Any(key => !columns.Contains(key, StringComparer.OrdinalIgnoreCase))) throw new BuildException("Incremental unique_key must name target columns.");
    }
    private static AdapterCommand Command(string sql) => new(sql, ImmutableArray<AdapterParameter>.Empty);
}
