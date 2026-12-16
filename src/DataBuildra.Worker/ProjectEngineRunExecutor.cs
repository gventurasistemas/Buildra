using System.Text.Json;
using DataBuildra.Adapters.Abstractions;
using DataBuildra.Adapters.DuckDb;
using DataBuildra.Adapters.PostgreSql;
using DataBuildra.Adapters.SqlServer;
using DataBuildra.Artifacts;
using DataBuildra.Compiler;
using DataBuildra.Core;
using DataBuildra.Engine;
using DataBuildra.Loader;
using DataBuildra.Jinja.Dbt;

namespace DataBuildra.Worker;

public sealed class ProjectEngineRunExecutor : IEngineRunExecutor
{
    public async Task ExecuteAsync(WorkerRun run, CancellationToken cancellationToken)
    {
        using var payload = JsonDocument.Parse(run.Payload);
        var root = payload.RootElement.TryGetProperty("projectRoot", out var path) ? path.GetString() : null;
        if (string.IsNullOrWhiteSpace(root)) throw new BuildException("Worker payload does not contain projectRoot.");
        var projectRoot = Path.GetFullPath(root);
        if (!Directory.Exists(projectRoot) || new DirectoryInfo(projectRoot).Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new BuildException("Worker projectRoot is unavailable or linked.");

        var isDbt = File.Exists(Path.Combine(projectRoot, "dbt_project.yml"));
        Project project;
        Profile profile;
        DbtJinjaCompilationOptions? compilation = null;
        string? connection;
        if (isDbt)
        {
            var loaded = DbtProjectLoader.Load(projectRoot);
            project = loaded.Project; profile = loaded.Profile; connection = loaded.ConnectionString; compilation = loaded.Compilation;
        }
        else
        {
            project = ProjectLoader.Load(projectRoot);
            profile = ProjectLoader.LoadProfile(project);
            connection = Environment.GetEnvironmentVariable(profile.ConnectionStringEnv);
        }
        if (string.IsNullOrWhiteSpace(connection)) throw new BuildException($"Connection environment variable '{profile.ConnectionStringEnv}' is not set.");

        var registry = new AdapterRegistry([new SqlServerAdapterFactory(), new PostgreSqlAdapterFactory(), new DuckDbAdapterFactory()]);
        var adapter = registry.Create(profile.Adapter, new AdapterFactoryOptions(connection, profile.TimeoutSeconds, profile.TrustCert));
        if (adapter is not IDatabaseAdapter executionAdapter) throw new BuildException($"Adapter '{profile.Adapter}' cannot execute database models.");
        var session = new CompilationSession(project, profile.Adapter, new Dictionary<string, Relation>(), compilation, true);
        var plan = session.Plan;
        var results = await new ExecutionEngine(executionAdapter).RunAsync(plan, new ExecutionOptions(true, false), cancellationToken);
        var store = new AtomicFileArtifactStore(Path.Combine(projectRoot, "target"));
        await store.WriteAsync(ArtifactBuilder.RunResults("worker", results), cancellationToken);
        if (results.Any(item => item.Status != NodeStatus.Success)) throw new BuildException("Worker execution failed.");
    }
}
