using DataBuildra.Worker;

var connection = Environment.GetEnvironmentVariable("DATABUILDRA_API_CONNECTION_STRING")
    ?? throw new InvalidOperationException("DATABUILDRA_API_CONNECTION_STRING is required.");
var workerId = Environment.GetEnvironmentVariable("DATABUILDRA_WORKER_ID") ?? Environment.MachineName;
var maxConcurrent = int.TryParse(Environment.GetEnvironmentVariable("DATABUILDRA_WORKER_MAX_CONCURRENT"), out var configured) ? configured : 1;
using var quota = new WorkerExecutionQuota(maxConcurrent);
var worker = new PersistentWorker(new PostgresRunQueue(connection), new ProjectEngineRunExecutor(), TimeProvider.System, quota: quota);
using var shutdown = new CancellationTokenSource();
Console.CancelKeyPress += (_, args) => { args.Cancel = true; shutdown.Cancel(); };
try
{
    while (!shutdown.IsCancellationRequested)
    {
        var processed = await worker.ProcessOneAsync(workerId, TimeSpan.FromMinutes(2), shutdown.Token);
        if (!processed) await Task.Delay(TimeSpan.FromSeconds(1), shutdown.Token);
    }
}
catch (OperationCanceledException) when (shutdown.IsCancellationRequested) { }
