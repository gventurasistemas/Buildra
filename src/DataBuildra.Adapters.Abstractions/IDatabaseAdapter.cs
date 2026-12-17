using DataBuildra.Core;
namespace DataBuildra.Adapters.Abstractions;
public interface IDatabaseAdapter
{
    Task CheckConnectionAsync(CancellationToken cancellationToken);
    Task MaterializeAsync(CompiledModel model, CancellationToken cancellationToken);
    Task<long> CountFailuresAsync(Model model, DataTest test, CancellationToken cancellationToken);
}

public interface ITransientErrorClassifier
{
    bool IsTransient(Exception exception);
}

public interface IQualityFailureStore
{
    Task StoreFailuresAsync(Model model, DataTest test, CancellationToken cancellationToken);
}

public interface IHookExecutor
{
    Task ExecuteHookAsync(string sql, CancellationToken cancellationToken);
}

public interface ISeedAdapter
{
    Task ReplaceSeedAsync(SeedDocument seed, string schema, CancellationToken cancellationToken);
}

/// <summary>Optional streaming seed contract. Implementations must preserve atomic replacement.</summary>
public interface IStreamingSeedAdapter
{
    Task ReplaceSeedAsync(string name, IReadOnlyList<string> headers, IReadOnlyList<string> types,
        IAsyncEnumerable<IReadOnlyList<string>> rows, string schema, CancellationToken cancellationToken);
}

public interface ISnapshotAdapter
{
    Task ApplySnapshotAsync(string schema, string table, string sourceSql, string uniqueKey, string changeColumn, SnapshotDeletePolicy deletionPolicy, SnapshotStrategy strategy, CancellationToken cancellationToken);
}

public interface IFreshnessAdapter
{
    Task<DateTimeOffset?> GetFreshnessAsync(SourceDefinition source, CancellationToken cancellationToken);
}
