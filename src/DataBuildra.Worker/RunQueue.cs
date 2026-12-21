using Dapper;
using DataBuildra.Core;
using DataBuildra.Engine;
using Npgsql;
using System.Diagnostics;

// Queue é terminologia de domínio do contrato distribuído; os parâmetros espelham o contrato público.
#pragma warning disable CA1711, CA1725

namespace DataBuildra.Worker;

public enum WorkerRunStatus { Queued, Running, Succeeded, Failed, Cancelled }
public sealed record WorkerRun(Guid Id, string IdempotencyKey, string Payload, WorkerRunStatus Status, DateTimeOffset CreatedAtUtc, string? LeaseOwner = null, DateTimeOffset? LeaseExpiresAtUtc = null, bool CancellationRequested = false, int Attempts = 0)
{
    public WorkerRun(Guid id, string idempotencyKey, string payload, string status, DateTime createdAtUtc, string? leaseOwner, DateTime? leaseExpiresAtUtc, bool cancellationRequested, int attempts)
        : this(id, idempotencyKey, payload, Enum.Parse<WorkerRunStatus>(status, true), new DateTimeOffset(DateTime.SpecifyKind(createdAtUtc, DateTimeKind.Utc)), leaseOwner, leaseExpiresAtUtc is null ? null : new DateTimeOffset(DateTime.SpecifyKind(leaseExpiresAtUtc.Value, DateTimeKind.Utc)), cancellationRequested, attempts) { }
}

public interface IRunQueue
{
    Task<WorkerRun> EnqueueAsync(string idempotencyKey, string payload, DateTimeOffset now, CancellationToken cancellationToken);
    Task<WorkerRun?> ClaimAsync(string workerId, TimeSpan lease, DateTimeOffset now, CancellationToken cancellationToken);
    Task<bool> HeartbeatAsync(Guid runId, string workerId, TimeSpan lease, DateTimeOffset now, CancellationToken cancellationToken);
    Task<bool> CompleteAsync(Guid runId, string workerId, WorkerRunStatus status, DateTimeOffset now, CancellationToken cancellationToken);
    Task<bool> RetryAsync(Guid runId, string workerId, DateTimeOffset now, CancellationToken cancellationToken);
    Task<bool> RequestCancellationAsync(Guid runId, CancellationToken cancellationToken);
    Task<WorkerRun?> GetAsync(Guid runId, CancellationToken cancellationToken);
}

public sealed class InMemoryRunQueue : IRunQueue
{
    private readonly object _gate = new();
    private readonly Dictionary<Guid, WorkerRun> _runs = [];
    private readonly Dictionary<string, Guid> _keys = new(StringComparer.Ordinal);
    public Task<WorkerRun> EnqueueAsync(string key, string payload, DateTimeOffset now, CancellationToken token) { token.ThrowIfCancellationRequested(); lock (_gate) { if (_keys.TryGetValue(key, out var id)) return Task.FromResult(_runs[id]); var run = new WorkerRun(Guid.NewGuid(), key, payload, WorkerRunStatus.Queued, now); _runs.Add(run.Id, run); _keys.Add(key, run.Id); return Task.FromResult(run); } }
    public Task<WorkerRun?> ClaimAsync(string worker, TimeSpan lease, DateTimeOffset now, CancellationToken token) { token.ThrowIfCancellationRequested(); lock (_gate) { var run = _runs.Values.OrderBy(x => x.CreatedAtUtc).FirstOrDefault(x => !x.CancellationRequested && (x.Status == WorkerRunStatus.Queued || (x.Status == WorkerRunStatus.Running && x.LeaseExpiresAtUtc <= now))); if (run is null) return Task.FromResult<WorkerRun?>(null); var claimed = run with { Status = WorkerRunStatus.Running, LeaseOwner = worker, LeaseExpiresAtUtc = now + lease, Attempts = run.Attempts + 1 }; _runs[run.Id] = claimed; return Task.FromResult<WorkerRun?>(claimed); } }
    public Task<bool> HeartbeatAsync(Guid id, string worker, TimeSpan lease, DateTimeOffset now, CancellationToken token) { token.ThrowIfCancellationRequested(); lock (_gate) { if (!_runs.TryGetValue(id, out var run) || run.Status != WorkerRunStatus.Running || run.LeaseOwner != worker || run.LeaseExpiresAtUtc <= now) return Task.FromResult(false); _runs[id] = run with { LeaseExpiresAtUtc = now + lease }; return Task.FromResult(true); } }
    public Task<bool> CompleteAsync(Guid id, string worker, WorkerRunStatus status, DateTimeOffset now, CancellationToken token) { token.ThrowIfCancellationRequested(); if (status is WorkerRunStatus.Queued or WorkerRunStatus.Running) throw new ArgumentOutOfRangeException(nameof(status)); lock (_gate) { if (!_runs.TryGetValue(id, out var run) || run.Status != WorkerRunStatus.Running || run.LeaseOwner != worker) return Task.FromResult(false); _runs[id] = run with { Status = run.CancellationRequested ? WorkerRunStatus.Cancelled : status, LeaseOwner = null, LeaseExpiresAtUtc = null }; return Task.FromResult(true); } }
    public Task<bool> RetryAsync(Guid id, string worker, DateTimeOffset now, CancellationToken token) { token.ThrowIfCancellationRequested(); lock (_gate) { if (!_runs.TryGetValue(id, out var run) || run.Status != WorkerRunStatus.Running || run.LeaseOwner != worker || run.CancellationRequested) return Task.FromResult(false); _runs[id] = run with { Status = WorkerRunStatus.Queued, LeaseOwner = null, LeaseExpiresAtUtc = null }; return Task.FromResult(true); } }
    public Task<bool> RequestCancellationAsync(Guid id, CancellationToken token) { token.ThrowIfCancellationRequested(); lock (_gate) { if (!_runs.TryGetValue(id, out var run) || run.Status is WorkerRunStatus.Succeeded or WorkerRunStatus.Failed or WorkerRunStatus.Cancelled) return Task.FromResult(false); _runs[id] = run.Status == WorkerRunStatus.Queued ? run with { Status = WorkerRunStatus.Cancelled, CancellationRequested = true } : run with { CancellationRequested = true }; return Task.FromResult(true); } }
    public Task<WorkerRun?> GetAsync(Guid id, CancellationToken token) { token.ThrowIfCancellationRequested(); lock (_gate) return Task.FromResult(_runs.TryGetValue(id, out var run) ? run : null); }
}

public interface IEngineRunExecutor { Task ExecuteAsync(WorkerRun run, CancellationToken cancellationToken); }
public interface IWorkerStatusSink { Task SetStatusAsync(WorkerRun run, WorkerRunStatus status, CancellationToken cancellationToken); }

public interface ICompiledRunResolver
{
    Task<(IReadOnlyList<CompiledModel> Models, ExecutionOptions Options)> ResolveAsync(WorkerRun run, CancellationToken cancellationToken);
}

public sealed class EngineRunExecutor(ExecutionEngine engine, ICompiledRunResolver resolver) : IEngineRunExecutor
{
    public async Task ExecuteAsync(WorkerRun run, CancellationToken cancellationToken)
    {
        var work = await resolver.ResolveAsync(run, cancellationToken);
        await engine.RunAsync(work.Models, work.Options, cancellationToken);
    }
}

public sealed class PersistentWorker(IRunQueue queue, IEngineRunExecutor executor, TimeProvider timeProvider, IWorkerStatusSink? statusSink = null, int maxRetries = 1, WorkerExecutionQuota? quota = null)
{
    public async Task<bool> ProcessOneAsync(string workerId, TimeSpan lease, CancellationToken cancellationToken)
    {
        var run = await queue.ClaimAsync(workerId, lease, timeProvider.GetUtcNow(), cancellationToken);
        if (run is null) return false;
        ActivityContext parent = default;
        try
        {
            using var payload = System.Text.Json.JsonDocument.Parse(run.Payload);
            if (payload.RootElement.TryGetProperty("traceparent", out var traceparent) && traceparent.ValueKind == System.Text.Json.JsonValueKind.String)
                ActivityContext.TryParse(traceparent.GetString(), null, out parent);
        }
        catch (System.Text.Json.JsonException) { }
        using var activity = WorkerObservability.ActivitySource.StartActivity("worker.run", ActivityKind.Consumer, parent);
        activity?.SetTag("databuildra.run_id", run.Id);
        activity?.SetTag("databuildra.worker_id", workerId);
        activity?.SetTag("databuildra.attempt", run.Attempts);
        await (statusSink?.SetStatusAsync(run, WorkerRunStatus.Running, cancellationToken) ?? Task.CompletedTask);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        using var heartbeatStop = new CancellationTokenSource();
        var heartbeat = HeartbeatAsync(run, workerId, lease, linked, heartbeatStop.Token);
        var quotaAcquired = false;
        try
        {
            if (quota is not null) { await quota.WaitAsync(linked.Token); quotaAcquired = true; }
            await executor.ExecuteAsync(run, linked.Token);
            var current = await queue.GetAsync(run.Id, cancellationToken);
            var status = current?.CancellationRequested == true ? WorkerRunStatus.Cancelled : WorkerRunStatus.Succeeded;
            await queue.CompleteAsync(run.Id, workerId, status, timeProvider.GetUtcNow(), cancellationToken);
            await (statusSink?.SetStatusAsync(run, status, cancellationToken) ?? Task.CompletedTask);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (OperationCanceledException) { await queue.CompleteAsync(run.Id, workerId, WorkerRunStatus.Cancelled, timeProvider.GetUtcNow(), CancellationToken.None); await (statusSink?.SetStatusAsync(run, WorkerRunStatus.Cancelled, CancellationToken.None) ?? Task.CompletedTask); }
        catch { if (run.Attempts <= maxRetries && await queue.RetryAsync(run.Id, workerId, timeProvider.GetUtcNow(), CancellationToken.None)) return true; await queue.CompleteAsync(run.Id, workerId, WorkerRunStatus.Failed, timeProvider.GetUtcNow(), CancellationToken.None); await (statusSink?.SetStatusAsync(run, WorkerRunStatus.Failed, CancellationToken.None) ?? Task.CompletedTask); }
        finally
        {
            if (quotaAcquired) quota!.Release();
            heartbeatStop.Cancel();
            try { await heartbeat; } catch (OperationCanceledException) { }
        }
        return true;
    }

    private async Task HeartbeatAsync(WorkerRun run, string workerId, TimeSpan lease, CancellationTokenSource execution, CancellationToken cancellationToken)
    {
        var interval = TimeSpan.FromMilliseconds(Math.Max(50, lease.TotalMilliseconds / 3));
        try
        {
            while (true)
            {
                await Task.Delay(interval, cancellationToken).ConfigureAwait(false);
                if (!await queue.HeartbeatAsync(run.Id, workerId, lease, timeProvider.GetUtcNow(), cancellationToken).ConfigureAwait(false))
                {
                    execution.Cancel();
                    return;
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
    }
}

public sealed class PostgresRunQueue(string connectionString) : IRunQueue
{
    public async Task<WorkerRun> EnqueueAsync(string key, string payload, DateTimeOffset now, CancellationToken token) { await using var c = await OpenAsync(token); return await c.QuerySingleAsync<WorkerRun>(new CommandDefinition("INSERT INTO databuildra_run_jobs (id,idempotency_key,payload,status,created_at_utc) VALUES (@Id,@key,CAST(@payload AS jsonb),'Queued',@now) ON CONFLICT (idempotency_key) DO UPDATE SET idempotency_key=EXCLUDED.idempotency_key RETURNING id AS Id,idempotency_key AS IdempotencyKey,payload::text AS Payload,status::text AS Status,created_at_utc AS CreatedAtUtc,lease_owner AS LeaseOwner,lease_expires_at_utc AS LeaseExpiresAtUtc,cancellation_requested AS CancellationRequested,attempts AS Attempts;", new { Id = Guid.NewGuid(), key, payload, now }, cancellationToken: token)); }
    public async Task<WorkerRun?> ClaimAsync(string worker, TimeSpan lease, DateTimeOffset now, CancellationToken token) { await using var c = await OpenAsync(token); return await c.QuerySingleOrDefaultAsync<WorkerRun>(new CommandDefinition("WITH candidate AS (SELECT id FROM databuildra_run_jobs WHERE cancellation_requested=false AND (status='Queued' OR (status='Running' AND lease_expires_at_utc <= @now)) ORDER BY created_at_utc FOR UPDATE SKIP LOCKED LIMIT 1) UPDATE databuildra_run_jobs j SET status='Running',lease_owner=@worker,lease_expires_at_utc=@expires,attempts=j.attempts+1 FROM candidate WHERE j.id=candidate.id RETURNING j.id AS Id,j.idempotency_key AS IdempotencyKey,j.payload AS Payload,j.status::text AS Status,j.created_at_utc AS CreatedAtUtc,j.lease_owner AS LeaseOwner,j.lease_expires_at_utc AS LeaseExpiresAtUtc,j.cancellation_requested AS CancellationRequested,j.attempts AS Attempts;", new { worker, now, expires = now + lease }, cancellationToken: token)); }
    public async Task<bool> HeartbeatAsync(Guid id, string worker, TimeSpan lease, DateTimeOffset now, CancellationToken token) => await ExecuteAsync("UPDATE databuildra_run_jobs SET lease_expires_at_utc=@expires WHERE id=@id AND status='Running' AND lease_owner=@worker AND lease_expires_at_utc>@now;", new { id, worker, now, expires = now + lease }, token) == 1;
    public async Task<bool> CompleteAsync(Guid id, string worker, WorkerRunStatus status, DateTimeOffset now, CancellationToken token) => await ExecuteAsync("UPDATE databuildra_run_jobs SET status=@status,lease_owner=NULL,lease_expires_at_utc=NULL WHERE id=@id AND status='Running' AND lease_owner=@worker;", new { id, worker, status = status.ToString() }, token) == 1;
    public async Task<bool> RetryAsync(Guid id, string worker, DateTimeOffset now, CancellationToken token) => await ExecuteAsync("UPDATE databuildra_run_jobs SET status='Queued',lease_owner=NULL,lease_expires_at_utc=NULL WHERE id=@id AND status='Running' AND lease_owner=@worker AND cancellation_requested=false;", new { id, worker }, token) == 1;
    public async Task<bool> RequestCancellationAsync(Guid id, CancellationToken token) => await ExecuteAsync("UPDATE databuildra_run_jobs SET cancellation_requested=true,status=CASE WHEN status='Queued' THEN 'Cancelled' ELSE status END WHERE id=@id AND status NOT IN ('Succeeded','Failed','Cancelled');", new { id }, token) == 1;
    public async Task<WorkerRun?> GetAsync(Guid id, CancellationToken token) { await using var c = await OpenAsync(token); return await c.QuerySingleOrDefaultAsync<WorkerRun>(new CommandDefinition("SELECT id AS Id,idempotency_key AS IdempotencyKey,payload AS Payload,status::text AS Status,created_at_utc AS CreatedAtUtc,lease_owner AS LeaseOwner,lease_expires_at_utc AS LeaseExpiresAtUtc,cancellation_requested AS CancellationRequested FROM databuildra_run_jobs WHERE id=@id;", new { id }, cancellationToken: token)); }
    private async Task<int> ExecuteAsync(string sql, object args, CancellationToken token) { await using var c = await OpenAsync(token); return await c.ExecuteAsync(new CommandDefinition(sql, args, cancellationToken: token)); }
    private async Task<NpgsqlConnection> OpenAsync(CancellationToken token) { var c = new NpgsqlConnection(connectionString); await c.OpenAsync(token); return c; }
}
#pragma warning restore CA1711, CA1725
