using DataBuildra.Worker;
using Xunit;

namespace DataBuildra.Tests;

public sealed class WorkerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task OnlyOneWorkerCanClaimTheSameQueuedRun()
    {
        var queue = new InMemoryRunQueue();
        await queue.EnqueueAsync("one", "{}", Now, default);
        var claims = await Task.WhenAll(queue.ClaimAsync("worker-a", TimeSpan.FromMinutes(1), Now, default), queue.ClaimAsync("worker-b", TimeSpan.FromMinutes(1), Now, default));
        Assert.Single(claims, claim => claim is not null);
    }

    [Fact]
    public async Task ExpiredLeaseIsRecoveredAfterCrashAndCanBeClaimedAgain()
    {
        var queue = new InMemoryRunQueue();
        var enqueued = await queue.EnqueueAsync("crash", "{}", Now, default);
        var first = await queue.ClaimAsync("dead-worker", TimeSpan.FromSeconds(10), Now, default);
        Assert.NotNull(first);
        var recovered = await queue.ClaimAsync("recovery-worker", TimeSpan.FromSeconds(10), Now.AddSeconds(11), default);
        Assert.NotNull(recovered);
        Assert.Equal(enqueued.Id, recovered.Id);
        Assert.Equal("recovery-worker", recovered.LeaseOwner);
    }

    [Fact]
    public async Task IdempotencyAndHeartbeatProtectActiveLease()
    {
        var queue = new InMemoryRunQueue();
        var first = await queue.EnqueueAsync("same", "{}", Now, default);
        var duplicate = await queue.EnqueueAsync("same", "ignored", Now.AddMinutes(1), default);
        Assert.Equal(first.Id, duplicate.Id);
        var claimed = await queue.ClaimAsync("worker", TimeSpan.FromSeconds(10), Now, default);
        Assert.NotNull(claimed);
        Assert.True(await queue.HeartbeatAsync(first.Id, "worker", TimeSpan.FromSeconds(10), Now.AddSeconds(9), default));
        Assert.Null(await queue.ClaimAsync("other", TimeSpan.FromSeconds(10), Now.AddSeconds(11), default));
    }

    [Fact]
    public async Task CancellationStopsQueuedRunAndPreventsClaim()
    {
        var queue = new InMemoryRunQueue();
        var run = await queue.EnqueueAsync("cancel", "{}", Now, default);
        Assert.True(await queue.RequestCancellationAsync(run.Id, default));
        Assert.Null(await queue.ClaimAsync("worker", TimeSpan.FromMinutes(1), Now, default));
        Assert.Equal(WorkerRunStatus.Cancelled, (await queue.GetAsync(run.Id, default))?.Status);
    }

    [Fact]
    public void WorkerMigrationHasLeaseAndCancellationFields()
    {
        var sql = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Migrations", "002_run_queue.sql"));
        Assert.Contains("lease_expires_at_utc", sql, StringComparison.Ordinal);
        Assert.Contains("cancellation_requested", sql, StringComparison.Ordinal);
        Assert.Contains("idempotency_key text NOT NULL UNIQUE", sql, StringComparison.Ordinal);
    }
}
