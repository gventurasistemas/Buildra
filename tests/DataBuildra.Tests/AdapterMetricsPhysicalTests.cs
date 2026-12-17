using System.Collections.Immutable;
using DataBuildra.Adapters.Abstractions;
using DataBuildra.Adapters.DuckDb;
using Xunit;

namespace DataBuildra.Tests;

public sealed class AdapterMetricsPhysicalTests
{
    [Fact]
    public async Task DuckDbSessionCachesCatalogAndPublishesRoundTripMetrics()
    {
        var database = Path.Combine(Path.GetTempPath(), $"databuildra-p41-15-{Guid.NewGuid():N}.duckdb");
        try
        {
            var adapter = new DuckDbAdapter($"Data Source={database}");
            await using (var session = await adapter.OpenSessionAsync(default))
            {
                await session.ExecuteAsync(new AdapterCommand(
                    "CREATE TABLE main.orders (id INTEGER NOT NULL)",
                    ImmutableArray<AdapterParameter>.Empty), default);

                var relation = new AdapterRelation("main", "orders");
                var first = await session.GetRelationAsync(relation, default);
                var second = await session.GetRelationAsync(relation, default);

                Assert.NotNull(first);
                Assert.Same(first, second);
                Assert.Equal(1, adapter.Metrics.SessionsOpened);
                Assert.Equal(1, adapter.Metrics.CommandsExecuted);
                Assert.Equal(1, adapter.Metrics.CatalogQueries);
            }

            var snapshot = adapter.Metrics;
            Assert.Equal(1, snapshot.SessionsClosed);
            Assert.True(snapshot.ElapsedMilliseconds >= 0);
        }
        finally
        {
            if (File.Exists(database)) File.Delete(database);
            if (File.Exists(database + ".wal")) File.Delete(database + ".wal");
        }
    }
}
