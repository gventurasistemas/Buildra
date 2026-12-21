using System.Collections.Immutable;
using DataBuildra.Adapters.Abstractions;
using DataBuildra.Adapters.DuckDb;
using DataBuildra.Core;
using Xunit;

namespace DataBuildra.Tests;

public sealed class MaterializationPhysicalTests
{
    [Fact]
    public async Task DuckDbStreamingSeedLoadsRowsWithoutSeedDocument()
    {
        var database = Path.Combine(Path.GetTempPath(), $"databuildra-p41-17-stream-{Guid.NewGuid():N}.duckdb");
        try
        {
            var adapter = new DuckDbAdapter($"Data Source={database}");
            var streaming = Assert.IsAssignableFrom<IStreamingSeedAdapter>(adapter);
            async IAsyncEnumerable<IReadOnlyList<string>> Rows()
            {
                for (var i = 1; i <= 1000; i++) { await Task.Yield(); yield return [i.ToString(System.Globalization.CultureInfo.InvariantCulture), $"name-{i}"]; }
            }
            await streaming.ReplaceSeedAsync("orders", ["id", "name"], ["BIGINT", "VARCHAR"], Rows(), "analytics", default);
            await using var session = await adapter.OpenSessionAsync(default);
            var result = await session.QueryAsync(new AdapterCommand("SELECT COUNT(*) AS count FROM analytics.orders", ImmutableArray<AdapterParameter>.Empty), default);
            Assert.Equal(1000L, Convert.ToInt64(Assert.Single(result).Values["count"], System.Globalization.CultureInfo.InvariantCulture));
        }
        finally { if (File.Exists(database)) File.Delete(database); if (File.Exists(database + ".wal")) File.Delete(database + ".wal"); }
    }

    [Fact]
    public async Task DuckDbStreamingSeedRollsBackWhenCancelledMidBatch()
    {
        var database = Path.Combine(Path.GetTempPath(), $"databuildra-p41-17-rollback-{Guid.NewGuid():N}.duckdb");
        try
        {
            var adapter = new DuckDbAdapter($"Data Source={database}"); var streaming = Assert.IsAssignableFrom<IStreamingSeedAdapter>(adapter); using var cancellation = new CancellationTokenSource();
            async IAsyncEnumerable<IReadOnlyList<string>> Rows()
            {
                for (var i = 1; i <= 1000; i++) { if (i == 300) cancellation.Cancel(); await Task.Yield(); yield return [i.ToString(System.Globalization.CultureInfo.InvariantCulture)]; }
            }
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => streaming.ReplaceSeedAsync("orders", ["id"], ["BIGINT"], Rows(), "analytics", cancellation.Token));
            await using var session = await adapter.OpenSessionAsync(default);
            Assert.Null(await session.GetRelationAsync(new AdapterRelation("analytics", "orders"), default));
        }
        finally { if (File.Exists(database)) File.Delete(database); if (File.Exists(database + ".wal")) File.Delete(database + ".wal"); }
    }

    [Fact]
    public async Task DuckDbSeedUsesParameterizedBatchesInsteadOfOneCommandPerRow()
    {
        var database = Path.Combine(Path.GetTempPath(), $"databuildra-p41-17-{Guid.NewGuid():N}.duckdb");
        try
        {
            var rows = Enumerable.Range(1, 1000).Select(value => (IReadOnlyList<string>)[value.ToString(System.Globalization.CultureInfo.InvariantCulture), $"name-{value}"]).ToArray();
            var adapter = new DuckDbAdapter($"Data Source={database}");
            await adapter.ReplaceSeedAsync(new SeedDocument("orders", ["id", "name"], rows, "fixture"), "analytics", default);

            await using var session = await adapter.OpenSessionAsync(default);
            var result = await session.QueryAsync(new AdapterCommand(
                "SELECT COUNT(*) AS count FROM analytics.orders",
                ImmutableArray<AdapterParameter>.Empty), default);
            Assert.Equal(1000L, Convert.ToInt64(Assert.Single(result).Values["count"], System.Globalization.CultureInfo.InvariantCulture));
            Assert.InRange(adapter.Metrics.CommandsExecuted, 1, 10);
        }
        finally
        {
            if (File.Exists(database)) File.Delete(database);
            if (File.Exists(database + ".wal")) File.Delete(database + ".wal");
        }
    }

    [Fact]
    public async Task DuckDbSeedCancellationDoesNotCreateOrPartiallyReplaceTarget()
    {
        var database = Path.Combine(Path.GetTempPath(), $"databuildra-p41-17-cancel-{Guid.NewGuid():N}.duckdb");
        try
        {
            var adapter = new DuckDbAdapter($"Data Source={database}");
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => adapter.ReplaceSeedAsync(
                new SeedDocument("orders", ["id"], [["1"]], "fixture"), "analytics", cancellation.Token));

            await using var session = await adapter.OpenSessionAsync(default);
            var catalog = await session.GetRelationAsync(new AdapterRelation("analytics", "orders"), default);
            Assert.Null(catalog);
        }
        finally
        {
            if (File.Exists(database)) File.Delete(database);
            if (File.Exists(database + ".wal")) File.Delete(database + ".wal");
        }
    }

    [Fact]
    public async Task DuckDbCoversTableIncrementalFullRefreshAndRollbackAtomically()
    {
        var database = Path.Combine(Path.GetTempPath(), $"databuildra-p41-16-{Guid.NewGuid():N}.duckdb");
        try
        {
            var adapter = new DuckDbAdapter($"Data Source={database}");

            await adapter.MaterializeAsync(Model("orders", Materialization.Table,
                "SELECT 1 AS id, 'first' AS label UNION ALL SELECT 2, 'second'"), default);
            Assert.Equal(["1:first", "2:second"], await Read(adapter));

            await adapter.MaterializeAsync(Model("orders", Materialization.Incremental,
                "SELECT 3 AS id, 'third' AS label", IncrementalConfig.Append), default);
            Assert.Equal(["1:first", "2:second", "3:third"], await Read(adapter));

            await adapter.MaterializeAsync(Model("orders", Materialization.Incremental,
                "SELECT 2 AS id, 'updated' AS label UNION ALL SELECT 4, 'fourth'",
                new IncrementalConfig(["id"], IncrementalStrategy.Upsert)), default);
            Assert.Equal(["1:first", "2:updated", "3:third", "4:fourth"], await Read(adapter));

            await adapter.MaterializeAsync(Model("orders", Materialization.Incremental,
                "SELECT 1 AS id, 'replaced' AS label UNION ALL SELECT 4, 'fourth'",
                new IncrementalConfig(["id"], IncrementalStrategy.DeleteInsert)), default);
            Assert.Equal(["1:replaced", "2:updated", "3:third", "4:fourth"], await Read(adapter));

            await adapter.MaterializeAsync(Model("orders", Materialization.Incremental,
                "SELECT 9 AS id, 'full' AS label",
                new IncrementalConfig(["id"], IncrementalStrategy.Upsert, FullRefresh: true)), default);
            Assert.Equal(["9:full"], await Read(adapter));

            await Assert.ThrowsAnyAsync<Exception>(() => adapter.MaterializeAsync(Model("orders", Materialization.Table,
                "SELECT * FROM missing_relation"), default));
            Assert.Equal(["9:full"], await Read(adapter));
        }
        finally
        {
            if (File.Exists(database)) File.Delete(database);
            if (File.Exists(database + ".wal")) File.Delete(database + ".wal");
        }
    }

    private static async Task<string[]> Read(DuckDbAdapter adapter)
    {
        await using var session = await adapter.OpenSessionAsync(default);
        var rows = await session.QueryAsync(new AdapterCommand(
            "SELECT id, label FROM analytics.orders ORDER BY id",
            ImmutableArray<AdapterParameter>.Empty), default);
        return rows.Select(row => $"{row.Values["id"]}:{row.Values["label"]}").ToArray();
    }

    private static CompiledModel Model(string name, Materialization materialization, string sql, IncrementalConfig? incremental = null) =>
        new(new Model(name, $"models/{name}.sql", new Relation("analytics", name), materialization, sql, [], incremental), sql, []);
}
