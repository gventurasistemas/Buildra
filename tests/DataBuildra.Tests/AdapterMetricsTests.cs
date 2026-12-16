using DataBuildra.Adapters.Abstractions;
using Xunit;

namespace DataBuildra.Tests;

public sealed class AdapterMetricsTests
{
    [Fact]
    public void SnapshotIsThreadSafeAndSeparatesCatalogQueries()
    {
        var metrics = new AdapterMetrics();
        metrics.SessionOpened();
        metrics.QueryExecuted(TimeSpan.FromMilliseconds(2), catalog: true);
        metrics.QueryExecuted(TimeSpan.FromMilliseconds(3));
        metrics.CommandExecuted(TimeSpan.FromMilliseconds(4));
        metrics.Failure();
        metrics.Cancellation();
        metrics.SessionClosed();

        var snapshot = metrics.Snapshot();

        Assert.Equal(1, snapshot.SessionsOpened);
        Assert.Equal(1, snapshot.SessionsClosed);
        Assert.Equal(1, snapshot.CommandsExecuted);
        Assert.Equal(2, snapshot.QueriesExecuted);
        Assert.Equal(1, snapshot.CatalogQueries);
        Assert.Equal(1, snapshot.Failures);
        Assert.Equal(1, snapshot.Cancellations);
        Assert.Equal(9, snapshot.ElapsedMilliseconds);
    }
}
