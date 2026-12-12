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
    Task StoreFailureCountAsync(Model model, DataTest test, long failures, CancellationToken cancellationToken);
}
