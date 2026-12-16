using DataBuildra.Scheduler;

var connection = Environment.GetEnvironmentVariable("DATABUILDRA_API_CONNECTION_STRING")
    ?? throw new InvalidOperationException("DATABUILDRA_API_CONNECTION_STRING is required.");
_ = new PostgresScheduleOccurrenceStore(connection);
using var shutdown = new CancellationTokenSource();
Console.CancelKeyPress += (_, args) => { args.Cancel = true; shutdown.Cancel(); };
try { await Task.Delay(Timeout.InfiniteTimeSpan, shutdown.Token); }
catch (OperationCanceledException) when (shutdown.IsCancellationRequested) { }
