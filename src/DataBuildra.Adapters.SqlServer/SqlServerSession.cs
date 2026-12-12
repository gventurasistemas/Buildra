using System.Collections.Immutable;
using DataBuildra.Adapters.Abstractions;
using DataBuildra.Core;
using Microsoft.Data.SqlClient;

namespace DataBuildra.Adapters.SqlServer;

internal sealed class SqlServerSession(SqlConnection connection, int timeoutSeconds) : IAdapterSession
{
    private SqlTransaction? _transaction;
    private bool _disposed;

    public async ValueTask<AdapterCommandResult> ExecuteAsync(AdapterCommand command, CancellationToken cancellationToken)
    {
        await using var sqlCommand = CreateCommand(command);
        var affectedRows = await sqlCommand.ExecuteNonQueryAsync(cancellationToken);
        return new AdapterCommandResult(affectedRows);
    }

    public async ValueTask<ImmutableArray<AdapterRow>> QueryAsync(AdapterCommand command, CancellationToken cancellationToken)
    {
        await using var sqlCommand = CreateCommand(command);
        await using var reader = await sqlCommand.ExecuteReaderAsync(cancellationToken);
        var rows = ImmutableArray.CreateBuilder<AdapterRow>();
        while (await reader.ReadAsync(cancellationToken))
        {
            var values = ImmutableDictionary.CreateBuilder<string, object?>(StringComparer.OrdinalIgnoreCase);
            for (var ordinal = 0; ordinal < reader.FieldCount; ordinal++)
                values.Add(reader.GetName(ordinal), reader.IsDBNull(ordinal) ? null : reader.GetValue(ordinal));
            rows.Add(new AdapterRow(values.ToImmutable()));
        }

        return rows.ToImmutable();
    }

    public async ValueTask<CatalogRelation?> GetRelationAsync(AdapterRelation relation, CancellationToken cancellationToken)
    {
        var table = await QueryAsync(new AdapterCommand(
            "SELECT TABLE_TYPE FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = @schema AND TABLE_NAME = @name",
            [new AdapterParameter("schema", relation.Schema), new AdapterParameter("name", relation.Name)]), cancellationToken);
        if (table.IsDefaultOrEmpty)
            return null;

        var tableType = Convert.ToString(table[0].Values["TABLE_TYPE"], System.Globalization.CultureInfo.InvariantCulture);
        var kind = string.Equals(tableType, "VIEW", StringComparison.OrdinalIgnoreCase)
            ? CatalogRelationKind.View
            : CatalogRelationKind.Table;
        var columns = await QueryAsync(new AdapterCommand(
            "SELECT COLUMN_NAME, DATA_TYPE, IS_NULLABLE FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA = @schema AND TABLE_NAME = @name ORDER BY ORDINAL_POSITION",
            [new AdapterParameter("schema", relation.Schema), new AdapterParameter("name", relation.Name)]), cancellationToken);
        return new CatalogRelation(relation, kind, columns.Select(static row => new AdapterColumn(
            Convert.ToString(row.Values["COLUMN_NAME"], System.Globalization.CultureInfo.InvariantCulture)!,
            Convert.ToString(row.Values["DATA_TYPE"], System.Globalization.CultureInfo.InvariantCulture)!,
            string.Equals(Convert.ToString(row.Values["IS_NULLABLE"], System.Globalization.CultureInfo.InvariantCulture), "YES", StringComparison.OrdinalIgnoreCase))).ToImmutableArray());
    }

    public async ValueTask<IAdapterTransaction> BeginTransactionAsync(CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        if (_transaction is not null)
            throw new BuildException("Nested SQL Server transactions are not supported by the adapter contract.");

        _transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
        return new SqlServerTransaction(this, _transaction);
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
            return;

        _disposed = true;
        if (_transaction is not null)
        {
            await _transaction.RollbackAsync(CancellationToken.None);
            await _transaction.DisposeAsync();
            _transaction = null;
        }

        await connection.DisposeAsync();
    }

    internal async ValueTask CompleteTransactionAsync(SqlTransaction transaction, bool commit, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        if (!ReferenceEquals(transaction, _transaction))
            throw new BuildException("The SQL Server transaction is no longer active.");

        if (commit)
            await transaction.CommitAsync(cancellationToken);
        else
            await transaction.RollbackAsync(cancellationToken);
        await transaction.DisposeAsync();
        _transaction = null;
    }

    private SqlCommand CreateCommand(AdapterCommand command)
    {
        ThrowIfDisposed();
        var sqlCommand = new SqlCommand(command.Sql, connection, _transaction) { CommandTimeout = timeoutSeconds };
        foreach (var parameter in command.Parameters)
            sqlCommand.Parameters.Add(new SqlParameter($"@{parameter.Name}", parameter.Value ?? DBNull.Value));
        return sqlCommand;
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }
}

internal sealed class SqlServerTransaction(SqlServerSession session, SqlTransaction transaction) : IAdapterTransaction
{
    private bool _completed;

    public async ValueTask CommitAsync(CancellationToken cancellationToken)
    {
        if (_completed)
            throw new BuildException("The SQL Server transaction has already completed.");
        await session.CompleteTransactionAsync(transaction, true, cancellationToken);
        _completed = true;
    }

    public async ValueTask RollbackAsync(CancellationToken cancellationToken)
    {
        if (_completed)
            throw new BuildException("The SQL Server transaction has already completed.");
        await session.CompleteTransactionAsync(transaction, false, cancellationToken);
        _completed = true;
    }

    public async ValueTask DisposeAsync()
    {
        if (!_completed)
        {
            await session.CompleteTransactionAsync(transaction, false, CancellationToken.None);
            _completed = true;
        }
    }
}
