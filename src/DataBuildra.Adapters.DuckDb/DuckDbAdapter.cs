using System.Collections.Immutable;
using System.Data.Common;
using DataBuildra.Adapters.Abstractions;
using DataBuildra.Core;
using DuckDB.NET.Data;

namespace DataBuildra.Adapters.DuckDb;

public sealed class DuckDbDialect : IAdapterDialect
{
    public string Name => "duckdb";
    public string QuoteIdentifier(string identifier) => $"\"{Identifier.Require(identifier)}\"";
    public string RenderRelation(AdapterRelation relation) => $"{QuoteIdentifier(relation.Schema)}.{QuoteIdentifier(relation.Name)}";
}

/// <summary>Local, file-backed DuckDB adapter. Its connection string is supplied by the host, never inferred.</summary>
public sealed class DuckDbAdapter : IDataBuildraAdapter, IAdapterMetrics, IDatabaseAdapter, IQualityFailureStore, IHookExecutor, ISeedAdapter, IStreamingSeedAdapter, ISnapshotAdapter, IFreshnessAdapter
{
    Task ISnapshotAdapter.ApplySnapshotAsync(string schema, string table, string sourceSql, string uniqueKey, string changeColumn, SnapshotDeletePolicy deletionPolicy, SnapshotStrategy strategy, CancellationToken cancellationToken) => ApplySnapshotAsync(schema, table, sourceSql, uniqueKey, changeColumn, deletionPolicy, cancellationToken, strategy);
    private readonly string connectionString;
    private readonly AdapterMetrics metrics = new();

    public DuckDbAdapter(string connectionString)
    {
        this.connectionString = string.IsNullOrWhiteSpace(connectionString)
            ? throw new BuildException("A DuckDB connection string is required.")
            : connectionString;
    }

    public string Name => "duckdb";
    public Version ContractVersion => AdapterContract.Version;
    public static int MaxParallelism => 1;
    public AdapterCapabilities Capabilities { get; } = new(true, true, true, false, true, true, true, false);
    public IAdapterDialect Dialect { get; } = new DuckDbDialect();
    public AdapterMetricsSnapshot Metrics => metrics.Snapshot();

    public async ValueTask<IAdapterSession> OpenSessionAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var connection = new DuckDBConnection(connectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            metrics.SessionOpened();
            return new InstrumentedAdapterSession(new Session(connection), metrics);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    public async Task CheckConnectionAsync(CancellationToken cancellationToken)
    {
        await using var session = await OpenSessionAsync(cancellationToken);
    }

    public async Task MaterializeAsync(CompiledModel model, CancellationToken cancellationToken)
    {
        await TransactionalMaterialization.MaterializeAsync(this, model, cancellationToken);
    }
    public async Task ExecuteHookAsync(string sql, CancellationToken cancellationToken)
    { await using var session = await OpenSessionAsync(cancellationToken); await session.ExecuteAsync(Command(sql), cancellationToken); }

    public async Task<long> CountFailuresAsync(Model model, DataTest test, CancellationToken cancellationToken)
    {
        var failures = FailureRows(model, test);
        await using var session = await OpenSessionAsync(cancellationToken);
        var row = AssertSingle(await session.QueryAsync(new AdapterCommand($"SELECT COUNT(*) AS failures FROM ({failures.Sql}) AS failures", failures.Parameters), cancellationToken));
        return Convert.ToInt64(row.Values["failures"], System.Globalization.CultureInfo.InvariantCulture);
    }
    public async Task StoreFailuresAsync(Model model, DataTest test, CancellationToken cancellationToken)
    {
        var failures = FailureRows(model, test);
        var table = FailureTable(model, test);
        await using var session = await OpenSessionAsync(cancellationToken);
        await session.ExecuteAsync(Command("CREATE SCHEMA IF NOT EXISTS databuildra_quality"), cancellationToken);
        await session.ExecuteAsync(new AdapterCommand($"CREATE OR REPLACE TABLE {table} AS {failures.Sql}", failures.Parameters), cancellationToken);
    }

    private (string Sql, ImmutableArray<AdapterParameter> Parameters) FailureRows(Model model, DataTest test)
    {
        if (test.Kind == "singular") return (test.Sql ?? throw new BuildException("Singular data test SQL is required."), []);
        var column = Dialect.QuoteIdentifier(test.Column ?? throw new BuildException("Data test column is required."));
        var relation = Dialect.RenderRelation(new AdapterRelation(model.Relation.Schema, model.Relation.Name));
        var sql = test.Kind switch
        {
            "not_null" => $"SELECT * FROM {relation} WHERE {column} IS NULL",
            "unique" => $"SELECT source.* FROM {relation} AS source INNER JOIN (SELECT {column} FROM {relation} WHERE {column} IS NOT NULL GROUP BY {column} HAVING COUNT(*) > 1) AS duplicates ON source.{column} = duplicates.{column}",
            "accepted_values" => $"SELECT * FROM {relation} WHERE {column} IS NOT NULL AND {column} NOT IN ({string.Join(", ", test.AcceptedValues!.Select((_, index) => $"$value{index}"))})",
            "relationships" => $"SELECT child.* FROM {relation} AS child WHERE child.{column} IS NOT NULL AND NOT EXISTS (SELECT 1 FROM {Dialect.QuoteIdentifier(test.RelatedModel!)} AS parent WHERE parent.{Dialect.QuoteIdentifier(test.RelatedColumn!)} = child.{column})",
            _ => throw new BuildException("Unsupported data test.")
        };
        var parameters = test.Kind == "accepted_values" ? test.AcceptedValues!.Select((value, index) => new AdapterParameter($"value{index}", value)).ToImmutableArray() : [];
        return (sql, parameters);
    }

    private string FailureTable(Model model, DataTest test) => $"{Dialect.QuoteIdentifier("databuildra_quality")}.{Dialect.QuoteIdentifier(Identifier.Require(model.Name) + "__" + Identifier.Require(test.Kind))}";

    public async Task<DateTimeOffset?> GetFreshnessAsync(SourceDefinition source, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        var policy = source.Freshness ?? throw new BuildException("Source freshness is not configured.");
        await using var session = await OpenSessionAsync(cancellationToken);
        var relation = Dialect.RenderRelation(new AdapterRelation(source.Relation.Schema, source.Relation.Name));
        var column = Dialect.QuoteIdentifier(policy.LoadedAtColumn);
        var row = (await session.QueryAsync(Command($"SELECT MAX({column}) AS loaded_at FROM {relation}"), cancellationToken)).SingleOrDefault();
        if (row is null || row.Values["loaded_at"] is null) return null;
        return row.Values["loaded_at"] switch
        {
            DateTimeOffset timestamp => timestamp.ToUniversalTime(),
            DateTime timestamp => new DateTimeOffset(DateTime.SpecifyKind(timestamp, DateTimeKind.Utc)),
            _ => throw new BuildException("DuckDB source freshness returned an unsupported timestamp type.")
        };
    }

    public async Task ApplySnapshotAsync(string schema, string table, string sourceSql, string uniqueKey, string checksumColumn, SnapshotDeletePolicy deletionPolicy, CancellationToken cancellationToken, SnapshotStrategy strategy = SnapshotStrategy.Check)
    {
        var target = Dialect.RenderRelation(new AdapterRelation(schema, table));
        var key = Dialect.QuoteIdentifier(uniqueKey); var checksum = Dialect.QuoteIdentifier(checksumColumn);
        var source = $"({sourceSql}) AS source";
        await using var session = await OpenSessionAsync(cancellationToken);
        await using var transaction = await session.BeginTransactionAsync(cancellationToken);
        try
        {
            await session.ExecuteAsync(Command($"CREATE SCHEMA IF NOT EXISTS {Dialect.QuoteIdentifier(schema)}"), cancellationToken);
            await session.ExecuteAsync(Command($"CREATE TABLE IF NOT EXISTS {target} AS SELECT source.{key}, source.{checksum}, CURRENT_TIMESTAMP AS valid_from_utc, CAST(NULL AS TIMESTAMPTZ) AS valid_to_utc, FALSE AS is_deleted FROM {source} WHERE FALSE"), cancellationToken);
            var changed = strategy == SnapshotStrategy.Timestamp ? $"source.{checksum} > target.{checksum} OR target.is_deleted" : $"source.{checksum} <> target.{checksum} OR target.is_deleted";
            var retained = strategy == SnapshotStrategy.Timestamp ? $"target.{checksum} >= source.{checksum}" : $"target.{checksum} = source.{checksum}";
            await session.ExecuteAsync(Command($"UPDATE {target} AS target SET valid_to_utc = CURRENT_TIMESTAMP FROM {source} WHERE target.{key} = source.{key} AND target.valid_to_utc IS NULL AND ({changed})"), cancellationToken);
            await session.ExecuteAsync(Command($"INSERT INTO {target} ({key}, {checksum}, valid_from_utc, valid_to_utc, is_deleted) SELECT source.{key}, source.{checksum}, CURRENT_TIMESTAMP, NULL, FALSE FROM {source} WHERE NOT EXISTS (SELECT 1 FROM {target} AS target WHERE target.{key} = source.{key} AND {retained} AND target.valid_to_utc IS NULL AND NOT target.is_deleted)"), cancellationToken);
            if (deletionPolicy != SnapshotDeletePolicy.Ignore)
            {
                var missing = $"target.valid_to_utc IS NULL AND NOT target.is_deleted AND NOT EXISTS (SELECT 1 FROM {source} WHERE source.{key} = target.{key})";
                if (deletionPolicy == SnapshotDeletePolicy.Tombstone)
                    await session.ExecuteAsync(Command($"INSERT INTO {target} ({key}, {checksum}, valid_from_utc, valid_to_utc, is_deleted) SELECT target.{key}, target.{checksum}, CURRENT_TIMESTAMP, NULL, TRUE FROM {target} AS target WHERE {missing}"), cancellationToken);
                await session.ExecuteAsync(Command($"UPDATE {target} AS target SET valid_to_utc = CURRENT_TIMESTAMP WHERE {missing}"), cancellationToken);
            }
            await transaction.CommitAsync(cancellationToken);
        }
        catch { await transaction.RollbackAsync(cancellationToken); throw; }
    }

    public async Task ReplaceSeedAsync(SeedDocument seed, string schema, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(seed);
        schema = Identifier.Require(schema);
        await using var session = await OpenSessionAsync(cancellationToken);
        var relation = new AdapterRelation(schema, seed.Name);
        var target = Dialect.RenderRelation(relation);
        await session.ExecuteAsync(Command($"CREATE SCHEMA IF NOT EXISTS {Dialect.QuoteIdentifier(schema)}"), cancellationToken);
        var columns = seed.Headers.Select(Identifier.Require).ToArray();
        var types = columns.Select((_, index) => InferType(seed.Rows.Select(row => row[index]))).ToArray();
        var existing = await session.GetRelationAsync(relation, cancellationToken);
        if (existing is null)
            await session.ExecuteAsync(Command($"CREATE TABLE {target} ({string.Join(", ", columns.Select((column, index) => $"{Dialect.QuoteIdentifier(column)} {types[index]}"))})"), cancellationToken);
        else if (existing.Kind != CatalogRelationKind.Table || !existing.Columns.Select(column => column.Name).SequenceEqual(columns, StringComparer.OrdinalIgnoreCase))
            throw new BuildException("Seed schema differs from the existing target relation.");

        await using var transaction = await session.BeginTransactionAsync(cancellationToken);
        try
        {
            await session.ExecuteAsync(Command($"DELETE FROM {target}"), cancellationToken);
            var names = string.Join(", ", columns.Select(Dialect.QuoteIdentifier));
            const int batchSize = 256;
            for (var offset = 0; offset < seed.Rows.Count; offset += batchSize)
            {
                var rows = seed.Rows.Skip(offset).Take(batchSize).ToArray();
                var parameters = ImmutableArray.CreateBuilder<AdapterParameter>(rows.Length * columns.Length);
                var values = new string[rows.Length];
                for (var rowIndex = 0; rowIndex < rows.Length; rowIndex++)
                {
                    var placeholders = new string[columns.Length];
                    for (var columnIndex = 0; columnIndex < columns.Length; columnIndex++)
                    {
                        var parameterName = $"p{rowIndex}_{columnIndex}";
                        placeholders[columnIndex] = $"${parameterName}";
                        parameters.Add(new AdapterParameter(parameterName, string.IsNullOrEmpty(rows[rowIndex][columnIndex]) ? null : rows[rowIndex][columnIndex]));
                    }
                    values[rowIndex] = $"({string.Join(", ", placeholders)})";
                }
                if (values.Length > 0)
                    await session.ExecuteAsync(new AdapterCommand($"INSERT INTO {target} ({names}) VALUES {string.Join(", ", values)}", parameters.ToImmutable()), cancellationToken);
            }
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task ReplaceSeedAsync(string name, IReadOnlyList<string> headers, IReadOnlyList<string> types, IAsyncEnumerable<IReadOnlyList<string>> rows, string schema, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name); ArgumentNullException.ThrowIfNull(headers); ArgumentNullException.ThrowIfNull(types); ArgumentNullException.ThrowIfNull(rows);
        schema = Identifier.Require(schema); name = Identifier.Require(name);
        if (headers.Count == 0 || headers.Count != types.Count || headers.Distinct(StringComparer.OrdinalIgnoreCase).Count() != headers.Count) throw new BuildException("Seed headers and types are invalid.");
        var columns = headers.Select(Identifier.Require).ToArray();
        await using var session = await OpenSessionAsync(cancellationToken);
        var relation = new AdapterRelation(schema, name); var target = Dialect.RenderRelation(relation);
        await session.ExecuteAsync(Command($"CREATE SCHEMA IF NOT EXISTS {Dialect.QuoteIdentifier(schema)}"), cancellationToken);
        var existing = await session.GetRelationAsync(relation, cancellationToken);
        var createTable = existing is null;
        if (existing is not null && (existing.Kind != CatalogRelationKind.Table || !existing.Columns.Select(column => column.Name).SequenceEqual(columns, StringComparer.OrdinalIgnoreCase))) throw new BuildException("Seed schema differs from the existing target relation.");
        await using var transaction = await session.BeginTransactionAsync(cancellationToken);
        try
        {
            if (createTable) await session.ExecuteAsync(Command($"CREATE TABLE {target} ({string.Join(", ", columns.Select((column, index) => $"{Dialect.QuoteIdentifier(column)} {types[index]}"))})"), cancellationToken);
            await session.ExecuteAsync(Command($"DELETE FROM {target}"), cancellationToken);
            var names = string.Join(", ", columns.Select(Dialect.QuoteIdentifier)); const int batchSize = 256;
            var batch = new List<IReadOnlyList<string>>(batchSize);
            await foreach (var row in rows.WithCancellation(cancellationToken))
            {
                if (row.Count != columns.Length) throw new BuildException("Seed CSV row has an invalid column count.");
                batch.Add(row);
                if (batch.Count == batchSize) { await InsertSeedBatchAsync(session, target, names, batch, cancellationToken); batch.Clear(); }
            }
            if (batch.Count > 0) await InsertSeedBatchAsync(session, target, names, batch, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch { await transaction.RollbackAsync(cancellationToken); throw; }
    }

    private static async Task InsertSeedBatchAsync(IAdapterSession session, string target, string names, List<IReadOnlyList<string>> rows, CancellationToken cancellationToken)
    {
        var parameters = ImmutableArray.CreateBuilder<AdapterParameter>(); var values = new string[rows.Count];
        for (var rowIndex = 0; rowIndex < rows.Count; rowIndex++) { var placeholders = new string[rows[rowIndex].Count]; for (var columnIndex = 0; columnIndex < placeholders.Length; columnIndex++) { var parameter = $"p{rowIndex}_{columnIndex}"; placeholders[columnIndex] = $"${parameter}"; parameters.Add(new AdapterParameter(parameter, string.IsNullOrEmpty(rows[rowIndex][columnIndex]) ? null : rows[rowIndex][columnIndex])); } values[rowIndex] = $"({string.Join(", ", placeholders)})"; }
        await session.ExecuteAsync(new AdapterCommand($"INSERT INTO {target} ({names}) VALUES {string.Join(", ", values)}", parameters.ToImmutable()), cancellationToken);
    }

    public static string RenderTable(string table, string sql) => $"CREATE OR REPLACE TABLE \"{Identifier.Require(table)}\" AS {sql};";
    public static string RenderSeed(string table) => $"DELETE FROM \"{Identifier.Require(table)}\"; INSERT INTO \"{Identifier.Require(table)}\" VALUES (?);";
    public static string RenderSnapshot(string table) => $"BEGIN TRANSACTION; UPDATE \"{Identifier.Require(table)}\" SET valid_to_utc=current_timestamp; COMMIT;";

    private static AdapterCommand Command(string sql) => new(sql, ImmutableArray<AdapterParameter>.Empty);
    private static AdapterRow AssertSingle(ImmutableArray<AdapterRow> rows) => rows.Length == 1 ? rows[0] : throw new BuildException("Quality query did not return exactly one count.");
    private static string InferType(IEnumerable<string> values)
    {
        var materialized = values.Where(value => !string.IsNullOrEmpty(value)).ToArray();
        if (materialized.Length == 0) return "VARCHAR";
        if (materialized.All(value => int.TryParse(value, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out _))) return "INTEGER";
        if (materialized.All(value => long.TryParse(value, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out _))) return "BIGINT";
        if (materialized.All(value => double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _))) return "DOUBLE";
        if (materialized.All(value => bool.TryParse(value, out _))) return "BOOLEAN";
        if (materialized.All(value => DateTimeOffset.TryParse(value, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind, out _))) return "TIMESTAMPTZ";
        return "VARCHAR";
    }

    private sealed class Session(DuckDBConnection connection) : IAdapterSession
    {
        private DbTransaction? transaction;
        public async ValueTask<AdapterCommandResult> ExecuteAsync(AdapterCommand command, CancellationToken cancellationToken)
        {
            await using var databaseCommand = CreateCommand(command);
            return new AdapterCommandResult(await databaseCommand.ExecuteNonQueryAsync(cancellationToken));
        }

        public async ValueTask<ImmutableArray<AdapterRow>> QueryAsync(AdapterCommand command, CancellationToken cancellationToken)
        {
            await using var databaseCommand = CreateCommand(command);
            await using var reader = await databaseCommand.ExecuteReaderAsync(cancellationToken);
            var rows = ImmutableArray.CreateBuilder<AdapterRow>();
            while (await reader.ReadAsync(cancellationToken))
            {
                var values = ImmutableDictionary.CreateBuilder<string, object?>(StringComparer.Ordinal);
                for (var index = 0; index < reader.FieldCount; index++)
                    values.Add(reader.GetName(index), reader.IsDBNull(index) ? null : reader.GetValue(index));
                rows.Add(new AdapterRow(values.ToImmutable()));
            }
            return rows.ToImmutable();
        }

        public async ValueTask<CatalogRelation?> GetRelationAsync(AdapterRelation relation, CancellationToken cancellationToken)
        {
            const string relationSql = "SELECT table_type FROM information_schema.tables WHERE table_schema = $schema AND table_name = $name";
            var types = await QueryAsync(new AdapterCommand(relationSql, [new AdapterParameter("schema", relation.Schema), new AdapterParameter("name", relation.Name)]), cancellationToken);
            var type = types.SingleOrDefault()?.Values.TryGetValue("table_type", out var value) == true ? Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) : null;
            if (type is null) return null;
            var kind = type.Equals("BASE TABLE", StringComparison.OrdinalIgnoreCase) ? CatalogRelationKind.Table : CatalogRelationKind.View;
            const string columnsSql = "SELECT column_name, data_type, is_nullable FROM information_schema.columns WHERE table_schema = $schema AND table_name = $name ORDER BY ordinal_position";
            var rows = await QueryAsync(new AdapterCommand(columnsSql, [new AdapterParameter("schema", relation.Schema), new AdapterParameter("name", relation.Name)]), cancellationToken);
            var columns = rows.Select(row => new AdapterColumn(
                Convert.ToString(row.Values["column_name"], System.Globalization.CultureInfo.InvariantCulture)!,
                Convert.ToString(row.Values["data_type"], System.Globalization.CultureInfo.InvariantCulture)!,
                string.Equals(Convert.ToString(row.Values["is_nullable"], System.Globalization.CultureInfo.InvariantCulture), "YES", StringComparison.OrdinalIgnoreCase))).ToImmutableArray();
            return new CatalogRelation(relation, kind, columns);
        }

        public async ValueTask<IAdapterTransaction> BeginTransactionAsync(CancellationToken cancellationToken)
        {
            if (transaction is not null) throw new BuildException("Nested adapter transactions are not supported.");
            transaction = await connection.BeginTransactionAsync(cancellationToken);
            return new Transaction(transaction, () => transaction = null);
        }

        public ValueTask DisposeAsync() => connection.DisposeAsync();

        private DuckDBCommand CreateCommand(AdapterCommand command)
        {
            var databaseCommand = connection.CreateCommand();
            databaseCommand.CommandText = command.Sql;
            databaseCommand.Transaction = transaction;
            foreach (var parameter in command.Parameters)
            {
                var databaseParameter = databaseCommand.CreateParameter();
                databaseParameter.ParameterName = parameter.Name;
                databaseParameter.Value = parameter.Value ?? DBNull.Value;
                databaseCommand.Parameters.Add(databaseParameter);
            }
            return databaseCommand;
        }
    }

    private sealed class Transaction(DbTransaction transaction, Action complete) : IAdapterTransaction
    {
        public async ValueTask CommitAsync(CancellationToken cancellationToken)
        {
            await transaction.CommitAsync(cancellationToken);
            await transaction.DisposeAsync();
            complete();
        }

        public async ValueTask RollbackAsync(CancellationToken cancellationToken)
        {
            await transaction.RollbackAsync(cancellationToken);
            await transaction.DisposeAsync();
            complete();
        }

        public ValueTask DisposeAsync()
        {
            complete();
            return transaction.DisposeAsync();
        }
    }
}
