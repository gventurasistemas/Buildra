using System.Collections.Immutable;
using System.Collections.Concurrent;

namespace DataBuildra.Adapters.Abstractions;

/// <summary>Immutable, provider-neutral snapshot of adapter I/O counters.</summary>
public sealed record AdapterMetricsSnapshot(
    long SessionsOpened,
    long SessionsClosed,
    long CommandsExecuted,
    long QueriesExecuted,
    long CatalogQueries,
    long Failures,
    long Cancellations,
    long ElapsedMilliseconds);

/// <summary>Thread-safe counter source used by adapters and optional host instrumentation.</summary>
public sealed class AdapterMetrics
{
    private long sessionsOpened;
    private long sessionsClosed;
    private long commandsExecuted;
    private long queriesExecuted;
    private long catalogQueries;
    private long failures;
    private long cancellations;
    private long elapsedMilliseconds;

    public void SessionOpened() => Interlocked.Increment(ref sessionsOpened);
    public void SessionClosed() => Interlocked.Increment(ref sessionsClosed);
    public void CommandExecuted(TimeSpan elapsed) { Interlocked.Increment(ref commandsExecuted); AddElapsed(elapsed); }
    public void QueryExecuted(TimeSpan elapsed, bool catalog = false)
    {
        Interlocked.Increment(ref queriesExecuted);
        if (catalog) Interlocked.Increment(ref catalogQueries);
        AddElapsed(elapsed);
    }
    public void Failure() => Interlocked.Increment(ref failures);
    public void Cancellation() => Interlocked.Increment(ref cancellations);

    public AdapterMetricsSnapshot Snapshot() => new(
        Interlocked.Read(ref sessionsOpened), Interlocked.Read(ref sessionsClosed),
        Interlocked.Read(ref commandsExecuted), Interlocked.Read(ref queriesExecuted),
        Interlocked.Read(ref catalogQueries), Interlocked.Read(ref failures),
        Interlocked.Read(ref cancellations), Interlocked.Read(ref elapsedMilliseconds));

    private void AddElapsed(TimeSpan elapsed) => Interlocked.Add(ref elapsedMilliseconds, Math.Max(0, (long)elapsed.TotalMilliseconds));
}

/// <summary>Optional metrics contract; existing adapters remain source compatible.</summary>
public interface IAdapterMetrics
{
    AdapterMetricsSnapshot Metrics { get; }
}

/// <summary>Decorates an adapter session with provider-neutral I/O metrics.</summary>
public sealed class InstrumentedAdapterSession(IAdapterSession inner, AdapterMetrics metrics) : IAdapterSession
{
    private readonly CatalogCache catalog = new();
    public ValueTask<AdapterCommandResult> ExecuteAsync(AdapterCommand command, CancellationToken cancellationToken)
    {
        catalog.Invalidate();
        return MeasureCommandAsync(command, cancellationToken);
    }

    public ValueTask<ImmutableArray<AdapterRow>> QueryAsync(AdapterCommand command, CancellationToken cancellationToken)
        => MeasureQueryAsync(command, cancellationToken);

    public ValueTask<CatalogRelation?> GetRelationAsync(AdapterRelation relation, CancellationToken cancellationToken)
        => catalog.GetAsync(relation, token => MeasureCatalogAsync(relation, token), cancellationToken);

    public ValueTask<IAdapterTransaction> BeginTransactionAsync(CancellationToken cancellationToken)
        => inner.BeginTransactionAsync(cancellationToken);

    public async ValueTask DisposeAsync()
    {
        try { await inner.DisposeAsync(); }
        finally { metrics.SessionClosed(); }
    }

    private async ValueTask<AdapterCommandResult> MeasureCommandAsync(AdapterCommand command, CancellationToken cancellationToken)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try { var result = await inner.ExecuteAsync(command, cancellationToken); metrics.CommandExecuted(watch.Elapsed); return result; }
        catch (OperationCanceledException) { metrics.Cancellation(); throw; }
        catch { metrics.Failure(); throw; }
    }

    private async ValueTask<ImmutableArray<AdapterRow>> MeasureQueryAsync(AdapterCommand command, CancellationToken cancellationToken)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try { var result = await inner.QueryAsync(command, cancellationToken); metrics.QueryExecuted(watch.Elapsed, IsCatalogSql(command.Sql)); return result; }
        catch (OperationCanceledException) { metrics.Cancellation(); throw; }
        catch { metrics.Failure(); throw; }
    }

    private async ValueTask<CatalogRelation?> MeasureCatalogAsync(AdapterRelation relation, CancellationToken cancellationToken)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try { var result = await inner.GetRelationAsync(relation, cancellationToken); metrics.QueryExecuted(watch.Elapsed, catalog: true); return result; }
        catch (OperationCanceledException) { metrics.Cancellation(); throw; }
        catch { metrics.Failure(); throw; }
    }

    private static bool IsCatalogSql(string sql) => sql.Contains("information_schema", StringComparison.OrdinalIgnoreCase)
        || sql.Contains("pg_catalog", StringComparison.OrdinalIgnoreCase)
        || sql.Contains("duckdb_", StringComparison.OrdinalIgnoreCase);
}

/// <summary>Session-local catalog cache. Writes invalidate all entries conservatively.</summary>
public sealed class CatalogCache
{
    private readonly ConcurrentDictionary<string, CatalogRelation> entries = new(StringComparer.OrdinalIgnoreCase);

    public async ValueTask<CatalogRelation?> GetAsync(AdapterRelation relation, Func<CancellationToken, ValueTask<CatalogRelation?>> loader, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(relation);
        ArgumentNullException.ThrowIfNull(loader);
        if (entries.TryGetValue(Key(relation), out var cached)) return cached;
        var loaded = await loader(cancellationToken);
        if (loaded is not null) entries[Key(relation)] = loaded;
        return loaded;
    }

    public void Invalidate() => entries.Clear();
    public int Count => entries.Count;
    private static string Key(AdapterRelation relation) => $"{relation.Schema}\0{relation.Name}";
}
