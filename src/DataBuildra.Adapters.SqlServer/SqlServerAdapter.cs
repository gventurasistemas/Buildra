using DataBuildra.Adapters.Abstractions;
using DataBuildra.Core;
using Microsoft.Data.SqlClient;

namespace DataBuildra.Adapters.SqlServer;

public sealed partial class SqlServerAdapter : IDatabaseAdapter, IDataBuildraAdapter, IAdapterMetrics, IQualityFailureStore, IHookExecutor, ISeedAdapter, IStreamingSeedAdapter, IFreshnessAdapter
{
    public async Task ExecuteHookAsync(string sql, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(sql)) throw new BuildException("Hook SQL is required.");
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection) { CommandTimeout = _timeoutSeconds };
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<DateTimeOffset?> GetFreshnessAsync(SourceDefinition source, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        var policy = source.Freshness ?? throw new BuildException("Source freshness is not configured.");
        var sql = RenderFreshnessSql(source.Relation, policy);
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection) { CommandTimeout = _timeoutSeconds };
        var value = await command.ExecuteScalarAsync(cancellationToken);
        return value is null or DBNull ? null : ToUtcTimestamp(value);
    }

    public static string RenderFreshnessSql(Relation relation, FreshnessPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(relation);
        ArgumentNullException.ThrowIfNull(policy);
        return $"SELECT MAX({Identifier.Quote(policy.LoadedAtColumn)}) FROM {relation.Sql};";
    }

    public async Task ApplySnapshotAsync(string schema, string table, string sourceSql, string uniqueKey, string checksumColumn, CancellationToken cancellationToken)
    {
        var sql = SqlServerSnapshot.Render(schema, table, sourceSql, uniqueKey, checksumColumn);
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection) { CommandTimeout = _timeoutSeconds };
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
    public async Task ReplaceSeedAsync(SeedDocument seed, string schema, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(seed);
        var target = $"{Identifier.Quote(schema)}.{Identifier.Quote(seed.Name)}";
        var columns = string.Join(", ", seed.Headers.Select(Identifier.Quote));
        var definitions = string.Join(", ", seed.Headers.Select(header => $"{Identifier.Quote(header)} nvarchar(max) NULL"));
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
        try
        {
            await using (var create = new SqlCommand($"IF OBJECT_ID(N'{target}', N'U') IS NULL CREATE TABLE {target} ({definitions}); DELETE FROM {target};", connection, transaction) { CommandTimeout = _timeoutSeconds }) await create.ExecuteNonQueryAsync(cancellationToken);
            var table = new System.Data.DataTable();
            foreach (var header in seed.Headers) table.Columns.Add(header, typeof(string));
            foreach (var row in seed.Rows) table.Rows.Add(row.Select(value => (object?)value ?? DBNull.Value).ToArray());
            using var bulk = new SqlBulkCopy(connection, SqlBulkCopyOptions.CheckConstraints, transaction)
            {
                DestinationTableName = target,
                BatchSize = 256,
                BulkCopyTimeout = _timeoutSeconds
            };
            foreach (var header in seed.Headers) bulk.ColumnMappings.Add(header, header);
            await bulk.WriteToServerAsync(table, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch { await transaction.RollbackAsync(cancellationToken); throw; }
    }
    public static string RenderSeedReplacePlan(SeedDocument seed, string schema = "analytics")
    {
        ArgumentNullException.ThrowIfNull(seed);
        var target = $"{Identifier.Quote(schema)}.{Identifier.Quote(seed.Name)}";
        var staging = $"{Identifier.Quote(schema)}.{Identifier.Quote(seed.Name + "__seed_staging")}";
        var columns = string.Join(", ", seed.Headers.Select(Identifier.Quote));
        return $"SET XACT_ABORT ON; BEGIN TRANSACTION; SELECT TOP (0) * INTO {staging} FROM {target}; -- bulk rows are parameterized by provider\nDELETE FROM {target}; INSERT INTO {target} ({columns}) SELECT {columns} FROM {staging}; DROP TABLE {staging}; COMMIT TRANSACTION;";
    }
    private readonly string _connectionString;
    private readonly int _timeoutSeconds;
    private readonly AdapterMetrics _metrics = new();

    public SqlServerAdapter(string connectionString, int timeoutSeconds, bool trustServerCertificate = false)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(timeoutSeconds, 1);
        _connectionString = ValidateTls(connectionString, trustServerCertificate);
        _timeoutSeconds = timeoutSeconds;
    }

    public string Name => "sqlserver";
    public Version ContractVersion => AdapterContract.Version;
    public AdapterCapabilities Capabilities { get; } = new(true, true, true, true, false, false, false, true);
    public IAdapterDialect Dialect { get; } = new SqlServerDialect();
    public AdapterMetricsSnapshot Metrics => _metrics.Snapshot();

    public async ValueTask<IAdapterSession> OpenSessionAsync(CancellationToken cancellationToken)
    {
        var connection = new SqlConnection(_connectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            _metrics.SessionOpened();
            return new InstrumentedAdapterSession(new SqlServerSession(connection, _timeoutSeconds), _metrics);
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

    public static string RenderMaterialization(CompiledModel node) =>
        SqlServerMaterialization.Render(node, node.Model.Materialization is Materialization.Table or Materialization.Incremental ? Guid.NewGuid() : Guid.Empty);

    public async Task MaterializeAsync(CompiledModel model, CancellationToken cancellationToken)
    {
        if (model.Model.Materialization == Materialization.Ephemeral)
            return;
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
        await using var command = new SqlCommand(SqlServerMaterialization.Render(model, model.Model.Materialization is Materialization.Table or Materialization.Incremental ? Guid.NewGuid() : Guid.Empty), connection, transaction) { CommandTimeout = _timeoutSeconds };
        await command.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<long> CountFailuresAsync(Model model, DataTest test, CancellationToken cancellationToken)
    {
        if (test.Kind == "singular") return await CountSqlRowsAsync(test.Sql!, cancellationToken);
        var sql = RenderQualitySql(model, test);

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection) { CommandTimeout = _timeoutSeconds };
        if (test.Kind == "accepted_values")
            for (var index = 0; index < test.AcceptedValues!.Count; index++) command.Parameters.AddWithValue($"@value{index}", test.AcceptedValues[index]);
        return Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken), System.Globalization.CultureInfo.InvariantCulture);
    }

    public static string RenderQualitySql(Model model, DataTest test)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(test);
        var column = Identifier.Quote(test.Column ?? throw new BuildException("Data test column is required."));
        var relation = model.Relation.Sql;
        return test.Kind switch
        {
            "not_null" => $"SELECT COUNT_BIG(*) FROM {relation} WHERE {column} IS NULL",
            "unique" => $"SELECT COUNT_BIG(*) FROM (SELECT {column} FROM {relation} WHERE {column} IS NOT NULL GROUP BY {column} HAVING COUNT_BIG(*) > 1) AS [duplicates]",
            "accepted_values" => $"SELECT COUNT_BIG(*) FROM {relation} WHERE {column} IS NOT NULL AND {column} NOT IN ({string.Join(", ", test.AcceptedValues!.Select((_, index) => $"@value{index}"))})",
            "relationships" => $"SELECT COUNT_BIG(*) FROM {relation} AS [child] WHERE [child].{column} IS NOT NULL AND NOT EXISTS (SELECT 1 FROM {Identifier.Quote(test.RelatedModel!)} AS [parent] WHERE [parent].{Identifier.Quote(test.RelatedColumn!)} = [child].{column})",
            _ => throw new BuildException("Unsupported data test.")
        };
    }

    public async Task StoreFailuresAsync(Model model, DataTest test, CancellationToken cancellationToken)
    {
        var rows = RenderFailureRows(model, test);
        var table = $"[databuildra_quality].{Identifier.Quote(Identifier.Require(model.Name) + "__" + Identifier.Require(test.Kind))}";
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using (var setup = new SqlCommand($"IF SCHEMA_ID(N'databuildra_quality') IS NULL EXEC(N'CREATE SCHEMA [databuildra_quality]'); IF OBJECT_ID(N'{table}', N'U') IS NOT NULL DROP TABLE {table};", connection) { CommandTimeout = _timeoutSeconds })
            await setup.ExecuteNonQueryAsync(cancellationToken);
        await using var command = new SqlCommand($"SELECT * INTO {table} FROM ({rows}) AS failures;", connection) { CommandTimeout = _timeoutSeconds };
        if (test.Kind == "accepted_values")
            for (var index = 0; index < test.AcceptedValues!.Count; index++) command.Parameters.AddWithValue($"@value{index}", test.AcceptedValues[index]);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public static string RenderFailureRows(Model model, DataTest test)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(test);
        if (test.Kind == "singular") return test.Sql ?? throw new BuildException("Singular data test SQL is required.");
        var column = Identifier.Quote(test.Column ?? throw new BuildException("Data test column is required."));
        var relation = model.Relation.Sql;
        return test.Kind switch
        {
            "not_null" => $"SELECT * FROM {relation} WHERE {column} IS NULL",
            "unique" => $"SELECT [source].* FROM {relation} AS [source] INNER JOIN (SELECT {column} FROM {relation} WHERE {column} IS NOT NULL GROUP BY {column} HAVING COUNT_BIG(*) > 1) AS [duplicates] ON [source].{column} = [duplicates].{column}",
            "accepted_values" => $"SELECT * FROM {relation} WHERE {column} IS NOT NULL AND {column} NOT IN ({string.Join(", ", test.AcceptedValues!.Select((_, index) => $"@value{index}"))})",
            "relationships" => $"SELECT [child].* FROM {relation} AS [child] WHERE [child].{column} IS NOT NULL AND NOT EXISTS (SELECT 1 FROM {Identifier.Quote(test.RelatedModel!)} AS [parent] WHERE [parent].{Identifier.Quote(test.RelatedColumn!)} = [child].{column})",
            _ => throw new BuildException("Unsupported data test.")
        };
    }

    private async Task<long> CountSqlRowsAsync(string sql, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection) { CommandTimeout = _timeoutSeconds };
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        long rows = 0;
        while (await reader.ReadAsync(cancellationToken)) rows++;
        return rows;
    }

    private static string ValidateTls(string connectionString, bool trustServerCertificate)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new BuildException("A SQL Server connection string is required.");

        SqlConnectionStringBuilder builder;
        try
        {
            builder = new SqlConnectionStringBuilder(connectionString);
        }
        catch (ArgumentException)
        {
            throw new BuildException("Invalid SQL Server connection string.");
        }

        var encryption = Convert.ToString(builder["Encrypt"], System.Globalization.CultureInfo.InvariantCulture);
        var tlsEnabled = string.Equals(encryption, "true", StringComparison.OrdinalIgnoreCase)
            || string.Equals(encryption, "mandatory", StringComparison.OrdinalIgnoreCase)
            || string.Equals(encryption, "strict", StringComparison.OrdinalIgnoreCase);
        if (!tlsEnabled)
            throw new BuildException("SQL Server connections require Encrypt=True.");
        if (builder.TrustServerCertificate && !trustServerCertificate)
            throw new BuildException("SQL Server connections require Encrypt=True and TrustServerCertificate=False.");

        if (trustServerCertificate && !IsLocalServer(builder.DataSource))
            throw new BuildException("trust_cert is allowed only for localhost or the current machine.");

        builder.TrustServerCertificate = trustServerCertificate;

        return builder.ConnectionString;
    }

    private static bool IsLocalServer(string dataSource)
    {
        var host = dataSource.Split(['\\', ','], 2)[0];
        return string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
            || string.Equals(host, ".", StringComparison.Ordinal)
            || string.Equals(host, "(local)", StringComparison.OrdinalIgnoreCase)
            || string.Equals(host, Environment.MachineName, StringComparison.OrdinalIgnoreCase);
    }

    private static DateTimeOffset ToUtcTimestamp(object value) => value switch
    {
        DateTimeOffset timestamp when timestamp.Offset == TimeSpan.Zero => timestamp,
        DateTime timestamp => new DateTimeOffset(DateTime.SpecifyKind(timestamp, DateTimeKind.Utc)),
        _ => throw new BuildException("SQL Server source freshness returned an unsupported timestamp type.")
    };
}
