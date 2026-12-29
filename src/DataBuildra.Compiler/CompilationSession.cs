using DataBuildra.Core;
using DataBuildra.Jinja.Dbt;

namespace DataBuildra.Compiler;

/// <summary>
/// Immutable compilation inputs and a single lazy plan shared by parse/compile
/// consumers in one command. Database effects are intentionally outside this
/// session; runtime rendering remains an explicit operation.
/// </summary>
public sealed class CompilationSession
{
    private static readonly CompilationCache SharedCache = new(32);
    private readonly Lazy<IReadOnlyList<CompiledModel>> plan;
    private int compileCount;

    public CompilationSession(Project project, string adapterName, IReadOnlyDictionary<string, Relation>? deferredRelations = null, DbtJinjaCompilationOptions? compilation = null, bool allowRuntimePlanning = false, string? configurationFingerprint = null, string? targetName = null)
    {
        Project = project ?? throw new ArgumentNullException(nameof(project));
        AdapterName = string.IsNullOrWhiteSpace(adapterName) ? throw new ArgumentException("Adapter name is required.", nameof(adapterName)) : adapterName;
        DeferredRelations = deferredRelations is null ? null : new Dictionary<string, Relation>(deferredRelations, StringComparer.OrdinalIgnoreCase);
        Compilation = compilation;
        AllowRuntimePlanning = allowRuntimePlanning;
        ConfigurationFingerprint = configurationFingerprint;
        TargetName = string.IsNullOrWhiteSpace(targetName) ? project.Profile : targetName;
        plan = new Lazy<IReadOnlyList<CompiledModel>>(() =>
        {
            Interlocked.Increment(ref compileCount);
            if (DeferredRelations is null && !AllowRuntimePlanning)
                return SharedCache.GetOrAdd(Project, AdapterName, () => ModelCompiler.Compile(Project, DeferredRelations, AdapterName, Compilation, false, TargetName), $"{ConfigurationFingerprint}|{TargetName}|{Compilation?.Macros.Fingerprint}");
            return ModelCompiler.Compile(Project, DeferredRelations, AdapterName, Compilation, AllowRuntimePlanning, TargetName);
        }, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public Project Project { get; }
    public string AdapterName { get; }
    public IReadOnlyDictionary<string, Relation>? DeferredRelations { get; }
    public DbtJinjaCompilationOptions? Compilation { get; }
    public bool AllowRuntimePlanning { get; }
    public string? ConfigurationFingerprint { get; }
    public string TargetName { get; }
    public int CompileCount => Volatile.Read(ref compileCount);
    public IReadOnlyList<CompiledModel> Plan => plan.Value;
}
