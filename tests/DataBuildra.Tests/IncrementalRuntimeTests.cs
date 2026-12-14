using System.Collections.Immutable;
using DataBuildra.Adapters.Abstractions;
using DataBuildra.Adapters.DuckDb;
using DataBuildra.Compiler;
using DataBuildra.Core;
using Xunit;

namespace DataBuildra.Tests;

public sealed class IncrementalRuntimeTests
{
    [Fact]
    public async Task CompilesAgainstPhysicalDuckDbCatalogAndExecutesRuntimeQueriesAsync()
    {
        var database = Path.Combine(Path.GetTempPath(), $"databuildra-p28-21-{Guid.NewGuid():N}.duckdb");
        try
        {
            var adapter = new DuckDbAdapter($"Data Source={database}");
            var project = Project("{% set probe = run_query('select 7 as value') %}{% if is_incremental() %}select 2 as id{% else %}select 1 as id{% endif %}{% statement audit %}create or replace table analytics.audit as select 7 as value{% endstatement %}");
            await using var session = await adapter.OpenSessionAsync(default);
            await session.ExecuteAsync(Command("create schema analytics"), default);

            var first = Assert.Single(await ModelCompiler.CompileRuntimeAsync(project, adapter, "dev", fullRefresh: false));
            Assert.Equal("select 1 as id", first.Sql);
            Assert.Null(await session.GetRelationAsync(new AdapterRelation("analytics", "orders"), default));

            await session.ExecuteAsync(Command($"create table analytics.orders as {first.Sql}"), default);
            var second = Assert.Single(await ModelCompiler.CompileRuntimeAsync(project, adapter, "dev", fullRefresh: false));
            Assert.Equal("select 2 as id", second.Sql);

            var refreshed = Assert.Single(await ModelCompiler.CompileRuntimeAsync(project, adapter, "dev", fullRefresh: true));
            Assert.Equal("select 1 as id", refreshed.Sql);
            var audit = await session.QueryAsync(Command("select value from analytics.audit"), default);
            Assert.Equal(7L, Convert.ToInt64(Assert.Single(audit).Values["value"], System.Globalization.CultureInfo.InvariantCulture));

            var offline = Assert.Single(ModelCompiler.Compile(Project("{% if is_incremental() %}select 2 as id{% else %}select 1 as id{% endif %}")));
            Assert.Equal("select 1 as id", offline.Sql);
        }
        finally
        {
            if (File.Exists(database)) File.Delete(database);
        }
    }

    [Fact]
    public async Task DoesNotTreatAViewAsAnIncrementalTargetAsync()
    {
        var database = Path.Combine(Path.GetTempPath(), $"databuildra-p28-21-{Guid.NewGuid():N}.duckdb");
        try
        {
            var adapter = new DuckDbAdapter($"Data Source={database}");
            await using var session = await adapter.OpenSessionAsync(default);
            await session.ExecuteAsync(Command("create schema analytics; create view analytics.orders as select 1 as id"), default);

            var compiled = Assert.Single(await ModelCompiler.CompileRuntimeAsync(Project("{% if is_incremental() %}select 2 as id{% else %}select 1 as id{% endif %}"), adapter, "dev", fullRefresh: false));
            Assert.Equal("select 1 as id", compiled.Sql);
        }
        finally
        {
            if (File.Exists(database)) File.Delete(database);
        }
    }

    private static AdapterCommand Command(string sql) => new(sql, ImmutableArray<AdapterParameter>.Empty);

    private static Project Project(string sql) => new(
        "runtime",
        ".",
        "dev",
        [new Model("orders", "models/orders.sql", new Relation("analytics", "orders"), Materialization.Incremental, sql, [], IncrementalConfig.Append)],
        new Dictionary<string, Relation>());
}
