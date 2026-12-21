namespace DataBuildra.Worker;

public sealed class WorkerExecutionQuota : IDisposable
{
    private readonly SemaphoreSlim slots;
    public WorkerExecutionQuota(int maxConcurrent) { ArgumentOutOfRangeException.ThrowIfLessThan(maxConcurrent, 1); slots = new(maxConcurrent, maxConcurrent); }
    public ValueTask WaitAsync(CancellationToken cancellationToken) => new(slots.WaitAsync(cancellationToken));
    public void Release() => slots.Release();
    public void Dispose() => slots.Dispose();
}
