using DataBuildra.Jinja;
using Xunit;

namespace DataBuildra.Jinja.Tests;

public sealed class JinjaCompilationCacheTests
{
    [Fact]
    public void ReusesAstAndBytecodeAndReportsHit()
    {
        var cache = new JinjaCompilationCache(2);
        var first = cache.Parse("model.sql", "select {{ 1 }}");
        var second = cache.Parse("model.sql", "select {{ 1 }}");
        Assert.True(first.Success && second.Success);
        Assert.Equal(1, cache.Hits);
        Assert.Equal(1, cache.Misses);
        Assert.True(cache.TryGetBytecode("model.sql", "select {{ 1 }}", out _));
    }

    [Fact]
    public void EvictsWhenCapacityIsReached()
    {
        var cache = new JinjaCompilationCache(1);
        cache.Parse("a.sql", "a");
        cache.Parse("b.sql", "b");
        Assert.Equal(1, cache.Count);
    }

    [Fact]
    public void ConcurrentParsesRemainConsistent()
    {
        var cache = new JinjaCompilationCache(4);
        Parallel.For(0, 16, _ => Assert.True(cache.Parse("same.sql", "{{ 2 + 2 }}").Success));
        Assert.Equal(1, cache.Count);
    }
}
