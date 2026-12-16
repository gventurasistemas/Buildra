using DataBuildra.Adapters.Abstractions;
using Xunit;

namespace DataBuildra.Tests;

public sealed class CatalogCacheTests
{
    [Fact]
    public async Task CachesPerRelationAndInvalidatesOnWrite()
    {
        var cache = new CatalogCache();
        var relation = new AdapterRelation("analytics", "orders");
        var calls = 0;
        ValueTask<CatalogRelation?> Loader(CancellationToken _) { calls++; return ValueTask.FromResult<CatalogRelation?>(new CatalogRelation(relation, CatalogRelationKind.Table, [])); }

        Assert.NotNull(await cache.GetAsync(relation, Loader, default));
        Assert.NotNull(await cache.GetAsync(relation, Loader, default));
        Assert.Equal(1, calls);
        Assert.Equal(1, cache.Count);
        cache.Invalidate();
        Assert.NotNull(await cache.GetAsync(relation, Loader, default));
        Assert.Equal(2, calls);
    }
}
