using DataBuildra.Adapters.SqlServer;
using DataBuildra.Compiler;
using DataBuildra.Core;
using Xunit;

namespace DataBuildra.Tests;

public sealed class IncrementalTests
{
    [Theory]
    [InlineData(IncrementalStrategy.Append)]
    [InlineData(IncrementalStrategy.Upsert)]
    [InlineData(IncrementalStrategy.DeleteInsert)]
    public void RendersTransactionalIncrementalStrategy(IncrementalStrategy strategy)
    {
        var keys = strategy == IncrementalStrategy.Append ? Array.Empty<string>() : ["id"];
        var node = Node(strategy, keys, "SELECT id, amount FROM [raw].[orders]");
        var sql = SqlServerMaterialization.CreateIncrementalPlan(node, Guid.Parse("22222222-2222-2222-2222-222222222222")).Sql;

        Assert.Contains("sp_getapplock", sql, StringComparison.Ordinal);
        Assert.Contains("SELECT * INTO [analytics].[orders__inc_", sql, StringComparison.Ordinal);
        Assert.Contains("DECLARE @columns nvarchar(max)", sql, StringComparison.Ordinal);
        Assert.Contains("DECLARE @insert_sql", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("INSERT INTO [analytics].[orders] SELECT *", sql, StringComparison.Ordinal);
        Assert.Contains("ROLLBACK TRANSACTION", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("MERGE", sql, StringComparison.OrdinalIgnoreCase);
        if (strategy == IncrementalStrategy.DeleteInsert) Assert.Contains("DELETE [target]", sql, StringComparison.Ordinal);
        if (strategy == IncrementalStrategy.Upsert) Assert.Contains("@update_sql", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsKeylessUpsertAndCompilesIsIncrementalOfflineAsFalse()
    {
        Assert.Throws<BuildException>(() => SqlServerMaterialization.CreateIncrementalPlan(Node(IncrementalStrategy.Upsert, [], "SELECT 1 AS id"), Guid.NewGuid()));
        var model = new Model("orders", "models/orders.sql", new Relation("analytics", "orders"), Materialization.Incremental, "SELECT {{ is_incremental() }} AS is_incremental", [], IncrementalConfig.Append);
        var project = new Project("demo", ".", "demo", [model], new Dictionary<string, Relation>());
        Assert.Equal("SELECT 0 AS is_incremental", Assert.Single(ModelCompiler.Compile(project)).Sql);
    }

    [Fact]
    public void DeleteInsertFixtureIsIdempotentAndAppliesLateUpdate()
    {
        var target = new Dictionary<int, decimal> { [1] = 10m, [2] = 20m };
        ApplyDeleteInsert(target, [(2, 25m), (3, 30m)]);
        ApplyDeleteInsert(target, [(2, 25m), (3, 30m)]);
        ApplyDeleteInsert(target, [(1, 15m)]);

        Assert.Equal(new Dictionary<int, decimal> { [1] = 15m, [2] = 25m, [3] = 30m }, target);
    }

    private static void ApplyDeleteInsert(Dictionary<int, decimal> target, IEnumerable<(int Id, decimal Amount)> source)
    {
        var rows = source.ToArray();
        foreach (var row in rows) target.Remove(row.Id);
        foreach (var row in rows) target[row.Id] = row.Amount;
    }

    private static CompiledModel Node(IncrementalStrategy strategy, IReadOnlyList<string> keys, string sql) =>
        new(new Model("orders", "models/orders.sql", new Relation("analytics", "orders"), Materialization.Incremental, sql, [], new IncrementalConfig(keys, strategy)), sql, []);
}
