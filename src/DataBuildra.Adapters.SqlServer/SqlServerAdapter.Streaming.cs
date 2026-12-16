using System.Data;
using DataBuildra.Adapters.Abstractions;
using DataBuildra.Core;
using Microsoft.Data.SqlClient;

namespace DataBuildra.Adapters.SqlServer;

public sealed partial class SqlServerAdapter
{
    public async Task ReplaceSeedAsync(string name, IReadOnlyList<string> headers, IReadOnlyList<string> types, IAsyncEnumerable<IReadOnlyList<string>> rows, string schema, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name); ArgumentNullException.ThrowIfNull(headers); ArgumentNullException.ThrowIfNull(types); ArgumentNullException.ThrowIfNull(rows);
        schema = Identifier.Require(schema); name = Identifier.Require(name);
        if (headers.Count == 0 || headers.Count != types.Count) throw new BuildException("Seed headers and types are invalid.");
        var columns = headers.Select(Identifier.Quote).ToArray(); var target = $"{Identifier.Quote(schema)}.{Identifier.Quote(name)}";
        await using var connection = new SqlConnection(_connectionString); await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
        try
        {
            var definitions = string.Join(", ", headers.Select((header, index) => $"{Identifier.Quote(header)} {MapType(types[index])} NULL"));
            await using (var create = new SqlCommand($"IF OBJECT_ID(N'{target}', N'U') IS NULL CREATE TABLE {target} ({definitions}); DELETE FROM {target};", connection, transaction) { CommandTimeout = _timeoutSeconds }) await create.ExecuteNonQueryAsync(cancellationToken);
            var batch = new DataTable(); foreach (var header in headers) batch.Columns.Add(header, typeof(string));
            await foreach (var row in rows.WithCancellation(cancellationToken))
            {
                if (row.Count != headers.Count) throw new BuildException("Seed CSV row has an invalid column count.");
                batch.Rows.Add(row.Select(value => (object?)value ?? DBNull.Value).ToArray());
                if (batch.Rows.Count == 256) { await WriteBatch(connection, transaction, target, headers, batch, cancellationToken); batch.Clear(); }
            }
            if (batch.Rows.Count > 0) await WriteBatch(connection, transaction, target, headers, batch, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch { await transaction.RollbackAsync(cancellationToken); throw; }
    }

    private async Task WriteBatch(SqlConnection connection, SqlTransaction transaction, string target, IReadOnlyList<string> headers, DataTable batch, CancellationToken token)
    {
        using var bulk = new SqlBulkCopy(connection, SqlBulkCopyOptions.CheckConstraints, transaction) { DestinationTableName = target, BatchSize = 256, BulkCopyTimeout = _timeoutSeconds };
        foreach (var header in headers) bulk.ColumnMappings.Add(header, header);
        await bulk.WriteToServerAsync(batch, token);
    }

    private static string MapType(string type) => type.ToUpperInvariant() switch { "BIGINT" => "bigint", "DOUBLE" => "float", "BOOLEAN" => "bit", "TIMESTAMPTZ" => "datetimeoffset", _ => "nvarchar(max)" };
}
