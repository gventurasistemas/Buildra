namespace DataBuildra.Api;

public sealed class ExecutionQuota : IDisposable
{
    private readonly SemaphoreSlim _slots;
    public ExecutionQuota(int maxConcurrent)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxConcurrent, 1);
        MaxConcurrent = maxConcurrent;
        _slots = new SemaphoreSlim(maxConcurrent, maxConcurrent);
    }
    public int MaxConcurrent { get; }
    public ValueTask WaitAsync(CancellationToken cancellationToken) => new(_slots.WaitAsync(cancellationToken));
    public void Release() => _slots.Release();
    public void Dispose() => _slots.Dispose();
}
