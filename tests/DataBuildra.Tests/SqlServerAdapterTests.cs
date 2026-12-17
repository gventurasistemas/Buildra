using DataBuildra.Adapters.Abstractions;
using DataBuildra.Adapters.SqlServer;
using DataBuildra.Core;
using Microsoft.Data.SqlClient;
using Xunit;

namespace DataBuildra.Tests;

public sealed class SqlServerAdapterTests
{
    [Fact]
    public async Task StreamingSeedUsesBulkCopyAndCanBeReadBackPhysically()
    {
        var connectionString = Environment.GetEnvironmentVariable("DATABUILDRA_SQLSERVER_TEST_CONNECTION")
            ?? "Server=localhost\\SQLEXPRESS02;Database=tempdb;Integrated Security=True;TrustServerCertificate=True";
        var name = "dbr_p4117_" + Guid.NewGuid().ToString("N")[..12];
        var adapter = new SqlServerAdapter(connectionString, 30, true);
        var streaming = Assert.IsAssignableFrom<IStreamingSeedAdapter>(adapter);
        async IAsyncEnumerable<IReadOnlyList<string>> Rows()
        {
            for (var i = 1; i <= 1000; i++) { await Task.Yield(); yield return [i.ToString(System.Globalization.CultureInfo.InvariantCulture), $"name-{i}"]; }
        }
        try
        {
            await streaming.ReplaceSeedAsync(name, ["id", "name"], ["BIGINT", "VARCHAR"], Rows(), "dbo", default);
            await using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync();
            await using var command = new SqlCommand($"SELECT COUNT(*) FROM [dbo].[{name}]", connection);
            Assert.Equal(1000, Convert.ToInt32(await command.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture));
        }
        finally
        {
            await using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync();
            await using var command = new SqlCommand($"IF OBJECT_ID(N'[dbo].[{name}]', N'U') IS NOT NULL DROP TABLE [dbo].[{name}]", connection);
            await command.ExecuteNonQueryAsync();
        }
    }

    [Fact]
    public async Task SnapshotRunsTwiceAndClosesPriorVersionPhysically()
    {
        var connectionString = Environment.GetEnvironmentVariable("DATABUILDRA_SQLSERVER_TEST_CONNECTION")
            ?? "Server=localhost\\SQLEXPRESS02;Database=tempdb;Integrated Security=True;TrustServerCertificate=True";
        var table = "dbr_p4118_" + Guid.NewGuid().ToString("N")[..12];
        var adapter = new SqlServerAdapter(connectionString, 30, true);
        try
        {
            await using (var connection = new SqlConnection(connectionString))
            {
                await connection.OpenAsync();
                await using var create = new SqlCommand($"CREATE TABLE [dbo].[{table}] ([id] bigint NOT NULL, [checksum] nvarchar(100) NOT NULL, [valid_from_utc] datetime2 NOT NULL, [valid_to_utc] datetime2 NULL, [is_deleted] bit NOT NULL)", connection);
                await create.ExecuteNonQueryAsync();
            }
            await adapter.ApplySnapshotAsync("dbo", table, "SELECT CAST(1 AS bigint) AS id, N'a' AS checksum", "id", "checksum", default);
            await adapter.ApplySnapshotAsync("dbo", table, "SELECT CAST(1 AS bigint) AS id, N'b' AS checksum", "id", "checksum", default);
            await using var verify = new SqlConnection(connectionString); await verify.OpenAsync();
            await using var query = new SqlCommand($"SELECT COUNT(*) FROM [dbo].[{table}] WHERE [valid_to_utc] IS NULL", verify);
            Assert.Equal(1, Convert.ToInt32(await query.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture));
        }
        finally
        {
            await using var connection = new SqlConnection(connectionString); await connection.OpenAsync();
            await using var drop = new SqlCommand($"IF OBJECT_ID(N'[dbo].[{table}]', N'U') IS NOT NULL DROP TABLE [dbo].[{table}]", connection); await drop.ExecuteNonQueryAsync();
        }
    }

    [Fact]
    public async Task FreshnessQualityAndHookExecutePhysically()
    {
        var connectionString = Environment.GetEnvironmentVariable("DATABUILDRA_SQLSERVER_TEST_CONNECTION")
            ?? "Server=localhost\\SQLEXPRESS02;Database=tempdb;Integrated Security=True;TrustServerCertificate=True";
        var schema = "dbr_p4118_" + Guid.NewGuid().ToString("N")[..8];
        var adapter = new SqlServerAdapter(connectionString, 30, true);
        var relation = new Relation(schema, "orders");
        try
        {
            await using (var connection = new SqlConnection(connectionString))
            {
                await connection.OpenAsync();
                await using (var createSchema = new SqlCommand($"CREATE SCHEMA [{schema}]", connection)) await createSchema.ExecuteNonQueryAsync();
                await using var create = new SqlCommand($"CREATE TABLE [{schema}].[orders] ([id] int, [state] nvarchar(20), [loaded_at] datetimeoffset); INSERT INTO [{schema}].[orders] VALUES (1, N'ok', '2026-12-15T10:00:00+00:00'), (2, N'bad', '2026-12-15T10:00:00+00:00');", connection);
                await create.ExecuteNonQueryAsync();
            }
            var model = new Model("orders", "models/orders.sql", relation, Materialization.Table, "SELECT 1", []);
            var quality = new DataTest("state", "accepted_values", AcceptedValues: ["ok"]);
            Assert.Equal(1, await adapter.CountFailuresAsync(model, quality, default));
            var loaded = await adapter.GetFreshnessAsync(new SourceDefinition("raw.orders", relation, new FreshnessPolicy("loaded_at", TimeSpan.FromHours(1), TimeSpan.FromHours(2))), default);
            Assert.Equal(new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero), loaded);
            await adapter.ExecuteHookAsync($"CREATE TABLE [{schema}].[hook_events] ([id] int); INSERT INTO [{schema}].[hook_events] VALUES (1);", default);
            await using var verify = new SqlConnection(connectionString); await verify.OpenAsync();
            await using var query = new SqlCommand($"SELECT COUNT(*) FROM [{schema}].[hook_events]", verify);
            Assert.Equal(1, Convert.ToInt32(await query.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture));
        }
        finally
        {
            await using var connection = new SqlConnection(connectionString); await connection.OpenAsync();
            await using var drop = new SqlCommand($"IF SCHEMA_ID(N'{schema}') IS NOT NULL BEGIN DROP TABLE IF EXISTS [{schema}].[hook_events]; DROP TABLE IF EXISTS [{schema}].[orders]; DROP SCHEMA [{schema}]; END", connection); await drop.ExecuteNonQueryAsync();
        }
    }

    [Fact]
    public void DeclaresV1ContractTlsAndDialectWithoutOpeningConnection()
    {
        var adapter = new SqlServerAdapter("Server=localhost;Database=DataBuildraTests;Integrated Security=True;Encrypt=True;TrustServerCertificate=False", 30);

        Assert.Equal("sqlserver", adapter.Name);
        Assert.Equal(AdapterContract.Version, adapter.ContractVersion);
        Assert.True(adapter.Capabilities.SupportsTransactions);
        Assert.True(adapter.Capabilities.SupportsCancellation);
        Assert.True(adapter.Capabilities.SupportsReplaceView);
        Assert.True(adapter.Capabilities.SupportsTablePromotion);
        Assert.True(adapter.Capabilities.SupportsLocks);
        Assert.Equal("[sales].[orders]", adapter.Dialect.RenderRelation(new AdapterRelation("sales", "orders")));
        Assert.Throws<BuildException>(() => adapter.Dialect.QuoteIdentifier("orders];drop"));
    }

    [Theory]
    [InlineData("Server=localhost;Database=DataBuildraTests;Integrated Security=True;Encrypt=False;TrustServerCertificate=False")]
    [InlineData("Server=localhost;Database=DataBuildraTests;Integrated Security=True;Encrypt=True;TrustServerCertificate=True")]
    public void RejectsInsecureTlsConfiguration(string connectionString) =>
        Assert.Throws<BuildException>(() => new SqlServerAdapter(connectionString, 30));

    [Fact]
    public void RejectsMissingConnectionStringAndInvalidTimeout()
    {
        Assert.Throws<BuildException>(() => new SqlServerAdapter(" ", 30));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SqlServerAdapter("Server=localhost;Database=DataBuildraTests;Integrated Security=True;Encrypt=True;TrustServerCertificate=False", 0));
    }

    [Fact]
    public void AllowsUntrustedCertificateOnlyWhenExplicitAndLocal()
    {
        var adapter = new SqlServerAdapter("Server=localhost\\SQLEXPRESS02;Database=DataBuildraTests;Integrated Security=True;Encrypt=True;TrustServerCertificate=True", 30, true);

        Assert.Equal("sqlserver", adapter.Name);
        Assert.Throws<BuildException>(() => new SqlServerAdapter("Server=sql.example.test;Database=DataBuildraTests;Integrated Security=True;Encrypt=True;TrustServerCertificate=True", 30, true));
        Assert.Throws<BuildException>(() => new SqlServerAdapter("Server=localhost;Database=DataBuildraTests;Integrated Security=True;Encrypt=True;TrustServerCertificate=True", 30));
    }
}
