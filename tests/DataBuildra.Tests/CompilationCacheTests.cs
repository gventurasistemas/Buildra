using DataBuildra.Compiler;
using DataBuildra.Core;
using Xunit;

namespace DataBuildra.Tests;

public sealed class CompilationCacheTests
{
    [Fact]
    public void ReusesPlanForSameContentAndInvalidatesChangedSql()
    {
        var cache = new CompilationCache(2);
        var first = Project("SELECT 1 AS id");
        var calls = 0;
        var a = cache.GetOrAdd(first, "sqlserver", () => { calls++; return ModelCompiler.Compile(first); });
        var b = cache.GetOrAdd(first, "sqlserver", () => { calls++; return ModelCompiler.Compile(first); });
        var changed = Project("SELECT 2 AS id");
        cache.GetOrAdd(changed, "sqlserver", () => { calls++; return ModelCompiler.Compile(changed); });
        Assert.Same(a, b);
        Assert.Equal(2, calls);
    }

    [Fact]
    public void EnforcesBoundedCapacity()
    {
        var cache = new CompilationCache(1);
        cache.GetOrAdd(Project("SELECT 1"), "sqlserver", () => []);
        cache.GetOrAdd(Project("SELECT 2"), "sqlserver", () => []);
        Assert.Equal(1, cache.Count);
    }

    [Fact]
    public void SupportsConcurrentReadersWithoutCorruptingEntries()
    {
        var cache = new CompilationCache(4);
        var project = Project("SELECT 3");
        Parallel.For(0, 32, _ => cache.GetOrAdd(project, "duckdb", () => ModelCompiler.Compile(project)));
        Assert.Equal(1, cache.Count);
        Assert.True(cache.TryGet(project, "duckdb", out var plan));
        Assert.Equal("model", Assert.Single(plan).Model.Name);
    }

    [Fact]
    public void InvalidatesWhenConfigurationFingerprintChanges()
    {
        var cache = new CompilationCache();
        var project = Project("SELECT 4");
        var calls = 0;
        cache.GetOrAdd(project, "duckdb", () => { calls++; return ModelCompiler.Compile(project); }, "yaml-a");
        cache.GetOrAdd(project, "duckdb", () => { calls++; return ModelCompiler.Compile(project); }, "yaml-b");
        Assert.Equal(2, calls);
    }

    private static Project Project(string sql) => new("cache", ".", "dev", [new Model("model", "models/model.sql", new Relation("analytics", "model"), Materialization.View, sql, [])], new Dictionary<string, Relation>());
}
