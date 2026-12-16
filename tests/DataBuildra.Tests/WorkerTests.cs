using DataBuildra.Worker;
using DataBuildra.Api;
using Npgsql;
using Dapper;
using System.Text.Json;
using System.Diagnostics;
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
    public async Task ExpiredWorkerCannotCompleteAfterFencing()
    {
        var queue = new InMemoryRunQueue();
        var run = await queue.EnqueueAsync("fence", "{}", Now, default);
        Assert.NotNull(await queue.ClaimAsync("old-worker", TimeSpan.FromSeconds(5), Now, default));
        Assert.NotNull(await queue.ClaimAsync("new-worker", TimeSpan.FromSeconds(5), Now.AddSeconds(6), default));
        Assert.False(await queue.CompleteAsync(run.Id, "old-worker", WorkerRunStatus.Succeeded, Now.AddSeconds(6), default));
        Assert.True(await queue.CompleteAsync(run.Id, "new-worker", WorkerRunStatus.Succeeded, Now.AddSeconds(6), default));
    }

    [Fact]
    public async Task TransientFailureIsRetriedOnceAndThenSucceeds()
    {
        var queue = new InMemoryRunQueue();
        var enqueued = await queue.EnqueueAsync("retry", "{}", Now, default);
        var executor = new FlakyExecutor();
        var worker = new PersistentWorker(queue, executor, TimeProvider.System, maxRetries: 1);
        Assert.True(await worker.ProcessOneAsync("worker", TimeSpan.FromMinutes(1), default));
        Assert.Equal(WorkerRunStatus.Queued, (await queue.GetAsync(enqueued.Id, default))!.Status);
        Assert.True(await worker.ProcessOneAsync("worker", TimeSpan.FromMinutes(1), default));
        var completed = await queue.GetAsync(enqueued.Id, default);
        Assert.Equal(WorkerRunStatus.Succeeded, completed!.Status);
        Assert.Equal(2, completed.Attempts);
    }

    [Fact]
    public async Task AutomaticHeartbeatKeepsLongExecutionLeased()
    {
        var queue = new InMemoryRunQueue();
        var enqueued = await queue.EnqueueAsync("heartbeat", "{}", Now, default);
        var worker = new PersistentWorker(queue, new DelayedExecutor(TimeSpan.FromMilliseconds(700)), TimeProvider.System, maxRetries: 0);
        Assert.True(await worker.ProcessOneAsync("heartbeat-worker", TimeSpan.FromMilliseconds(240), default));
        Assert.Equal(WorkerRunStatus.Succeeded, (await queue.GetAsync(enqueued.Id, default))!.Status);
    }

    [Fact]
    public async Task PostgresQueueRecoversExpiredLeaseAndFencesOldWorker()
    {
        var connection = Environment.GetEnvironmentVariable("DATABUILDRA_POSTGRES_TEST_CONNECTION") ?? throw new InvalidOperationException("DATABUILDRA_POSTGRES_TEST_CONNECTION is required for the worker queue suite.");
        await using var db = new NpgsqlConnection(connection);
        await db.OpenAsync();
        await db.ExecuteAsync(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Migrations", "002_run_queue.sql")));
        await db.ExecuteAsync("TRUNCATE databuildra_run_jobs");
        var firstQueue = new PostgresRunQueue(connection);
        var secondQueue = new PostgresRunQueue(connection);
        var enqueued = await firstQueue.EnqueueAsync("physical-fence", "{}", Now, default);
        var first = await firstQueue.ClaimAsync("crashed-worker", TimeSpan.FromSeconds(1), Now, default);
        Assert.NotNull(first);
        var recovered = await secondQueue.ClaimAsync("recovery-worker", TimeSpan.FromSeconds(1), Now.AddSeconds(2), default);
        Assert.NotNull(recovered);
        Assert.False(await firstQueue.CompleteAsync(enqueued.Id, "crashed-worker", WorkerRunStatus.Succeeded, Now.AddSeconds(2), default));
        Assert.True(await secondQueue.CompleteAsync(enqueued.Id, "recovery-worker", WorkerRunStatus.Succeeded, Now.AddSeconds(2), default));
        await db.ExecuteAsync("TRUNCATE databuildra_run_jobs");
    }

    [Fact]
    public async Task SeparateCrashProcessIsRecoveredAfterLeaseExpiry()
    {
        var connection = Environment.GetEnvironmentVariable("DATABUILDRA_POSTGRES_TEST_CONNECTION") ?? throw new InvalidOperationException("DATABUILDRA_POSTGRES_TEST_CONNECTION is required for the worker crash suite.");
        await using var db = new NpgsqlConnection(connection); await db.OpenAsync();
        await db.ExecuteAsync(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Migrations", "002_run_queue.sql"))); await db.ExecuteAsync("TRUNCATE databuildra_run_jobs");
        var queue = new PostgresRunQueue(connection); var now = DateTimeOffset.UtcNow; var run = await queue.EnqueueAsync("process-crash", "{}", now, default);
        var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
        var fixture = Path.Combine(repoRoot, "tests", "DataBuildra.WorkerCrashFixture", "bin", "Release", "net10.0", "DataBuildra.WorkerCrashFixture.dll");
        var start = new ProcessStartInfo("dotnet", $"\"{fixture}\"") { WorkingDirectory = repoRoot, RedirectStandardError = true, RedirectStandardOutput = true, UseShellExecute = false };
        start.Environment["DATABUILDRA_POSTGRES_TEST_CONNECTION"] = connection;
        using var child = Process.Start(start)!; await child.WaitForExitAsync();
        Assert.NotEqual(0, child.ExitCode);
        var recoveryNow = DateTimeOffset.UtcNow.AddSeconds(2);
        var recovered = await queue.ClaimAsync("restarted-worker", TimeSpan.FromSeconds(1), recoveryNow, default);
        Assert.Equal(run.Id, recovered?.Id);
        Assert.True(await queue.CompleteAsync(run.Id, "restarted-worker", WorkerRunStatus.Succeeded, recoveryNow, default));
        await db.ExecuteAsync("TRUNCATE databuildra_run_jobs");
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

    [Fact]
    public async Task WorkerUpdatesApiRunStatusThroughQueuePayload()
    {
        var metadata = new InMemoryMetadataStore();
        var project = await metadata.CreateProjectAsync("e2e", default);
        var run = await metadata.CreateRunAsync(project.Id, "e2e-key", default);
        Assert.NotNull(run);
        var queue = new InMemoryRunQueue();
        await new QueueRunDispatcher(queue).DispatchAsync(run!, null, default);
        var worker = new PersistentWorker(queue, new NoopExecutor(), TimeProvider.System, new MetadataRunStatusSink(metadata));
        Assert.True(await worker.ProcessOneAsync("worker", TimeSpan.FromMinutes(1), default));
        Assert.Equal("succeeded", (await metadata.GetRunAsync(run!.Id, default))!.Status);
    }

    private sealed class NoopExecutor : IEngineRunExecutor
    {
        public Task ExecuteAsync(WorkerRun run, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class FlakyExecutor : IEngineRunExecutor
    {
        private int _calls;
        public Task ExecuteAsync(WorkerRun run, CancellationToken cancellationToken) => Interlocked.Increment(ref _calls) == 1 ? Task.FromException(new InvalidOperationException("transient")) : Task.CompletedTask;
    }

    private sealed class DelayedExecutor(TimeSpan delay) : IEngineRunExecutor
    {
        public Task ExecuteAsync(WorkerRun run, CancellationToken cancellationToken) => Task.Delay(delay, cancellationToken);
    }

    [Fact]
    public async Task ProjectExecutorRunsNativeFixtureAgainstPostgresAndWritesArtifacts()
    {
        var connection = Environment.GetEnvironmentVariable("DATABUILDRA_POSTGRES_TEST_CONNECTION") ?? throw new InvalidOperationException("DATABUILDRA_POSTGRES_TEST_CONNECTION is required for the worker E2E suite.");
        var root = Directory.CreateTempSubdirectory("dbr-worker-e2e-");
        try
        {
            Directory.CreateDirectory(Path.Combine(root.FullName, "models"));
            await File.WriteAllTextAsync(Path.Combine(root.FullName, "databuildra.yml"), "name: worker_e2e\nconfig_version: 1\nprofile: warehouse\nmodels: {models: {schema: public, materialized: table}}\n");
            await File.WriteAllTextAsync(Path.Combine(root.FullName, "profiles.yml"), "warehouse:\n  target: dev\n  outputs:\n    dev:\n      adapter: postgres\n      connection_string_env: DATABUILDRA_POSTGRES_TEST_CONNECTION\n      schema: public\n      timeout_seconds: 30\n");
            await File.WriteAllTextAsync(Path.Combine(root.FullName, "models", "answer.sql"), "SELECT 42 AS answer");
            var metadata = new InMemoryMetadataStore();
            var project = await metadata.CreateProjectAsync("worker-e2e", default, root.FullName);
            var apiRun = await metadata.CreateRunAsync(project.Id, "e2e", default);
            var queue = new InMemoryRunQueue();
            await new QueueRunDispatcher(queue).DispatchAsync(apiRun!, project.ProjectRoot, default);
            var worker = new PersistentWorker(queue, new ProjectEngineRunExecutor(), TimeProvider.System, new MetadataRunStatusSink(metadata));
            Assert.True(await worker.ProcessOneAsync("e2e-worker", TimeSpan.FromMinutes(1), default));
            Assert.Equal("succeeded", (await metadata.GetRunAsync(apiRun!.Id, default))!.Status);
            Assert.Contains("success", await File.ReadAllTextAsync(Path.Combine(root.FullName, "target", "run_results.json")), StringComparison.OrdinalIgnoreCase);
            await using var db = new NpgsqlConnection(connection);
            await db.OpenAsync();
            Assert.Equal(42, await db.ExecuteScalarAsync<int>("SELECT answer FROM analytics.answer"));
            await using var cleanup = db.CreateCommand(); cleanup.CommandText = "DROP VIEW IF EXISTS analytics.answer; DROP TABLE IF EXISTS analytics.answer"; await cleanup.ExecuteNonQueryAsync();
        }
        finally { root.Delete(true); }
    }
}
