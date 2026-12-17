using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using DataBuildra.Worker;

namespace DataBuildra.Api;

public interface IRunDispatcher
{
    Task DispatchAsync(RunResponse run, string? projectRoot, CancellationToken cancellationToken);
    Task<bool> CancelAsync(Guid runId, CancellationToken cancellationToken);
}

public sealed class QueueRunDispatcher(IRunQueue queue) : IRunDispatcher
{
    private readonly ConcurrentDictionary<Guid, Guid> _queueRuns = new();

    public async Task DispatchAsync(RunResponse run, string? projectRoot, CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.Serialize(new { runId = run.Id, projectId = run.ProjectId, projectRoot, traceparent = Activity.Current?.Id });
        var queued = await queue.EnqueueAsync($"api:{run.Id:D}", payload, run.CreatedAtUtc, cancellationToken);
        _queueRuns[run.Id] = queued.Id;
    }

    public async Task<bool> CancelAsync(Guid runId, CancellationToken cancellationToken)
    {
        if (!_queueRuns.TryGetValue(runId, out var queueRunId)) return false;
        return await queue.RequestCancellationAsync(queueRunId, cancellationToken);
    }
}

public sealed class MetadataRunStatusSink(IMetadataStore store) : IWorkerStatusSink
{
    public async Task SetStatusAsync(WorkerRun run, WorkerRunStatus status, CancellationToken cancellationToken)
    {
        using var document = JsonDocument.Parse(run.Payload);
        if (!document.RootElement.TryGetProperty("runId", out var id) || id.ValueKind != JsonValueKind.String || !id.TryGetGuid(out var runId))
            throw new InvalidOperationException("Worker payload does not contain a valid API run id.");
        await store.SetRunStatusAsync(runId, status switch { WorkerRunStatus.Running => "running", WorkerRunStatus.Succeeded => "succeeded", WorkerRunStatus.Failed => "failed", WorkerRunStatus.Cancelled => "cancelled", _ => "queued" }, cancellationToken);
    }
}
