using System.Collections.Immutable;
using DataBuildra.Core;

namespace DataBuildra.Sdk;

public interface IProjectLoader
{
    ValueTask<ProjectDefinition> LoadAsync(ProjectLoadRequest request, CancellationToken cancellationToken);
}

public interface IModelCompiler
{
    ValueTask<ImmutableArray<CompiledNode>> CompileAsync(CompilationRequest request, CancellationToken cancellationToken);
}

public interface IDependencyGraph
{
    GraphDefinition Build(ImmutableArray<CompiledNode> nodes);
}

public interface IExecutionPlanner
{
    ValueTask<ExecutionPlan> PlanAsync(
        GraphDefinition graph,
        SelectionRequest selection,
        AdapterCapabilities capabilities,
        CancellationToken cancellationToken);
}

public interface IEngine
{
    ValueTask<RunResult> RunAsync(ExecutionPlan plan, RunContext context, CancellationToken cancellationToken);
}

public interface IArtifactStore
{
    ValueTask WriteAsync(ArtifactDocument artifact, CancellationToken cancellationToken);
}

public interface IStateStore
{
    ValueTask<StateSnapshot?> ReadAsync(string version, CancellationToken cancellationToken);
    ValueTask WriteAsync(StateSnapshot snapshot, CancellationToken cancellationToken);
}

public interface IAdapterFactory
{
    ValueTask<AdapterCapabilities> GetCapabilitiesAsync(string adapter, CancellationToken cancellationToken);
}
