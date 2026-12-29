using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text.Json;
using DataBuildra.Adapters.Abstractions;
using DataBuildra.Adapters.DuckDb;
using DataBuildra.Adapters.PostgreSql;
using DataBuildra.Adapters.SqlServer;
using DataBuildra.Advanced;
using DataBuildra.Artifacts;
using DataBuildra.Compiler;
using DataBuildra.Cli;
using DataBuildra.Core;
using DataBuildra.Engine;
using DataBuildra.Graph;
using DataBuildra.Jinja.Dbt;
using DataBuildra.Loader;
using DataBuildra.Sdk;
using DataBuildra.State;

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancellation.Cancel(); };
var adapters = PluginHost.CreateAdapterRegistry();
try
{
    var options = CliOptions.Parse(args);
    if (options.Command == "init")
    {
        ProjectInitializer.Create(options.InitDirectory!);
        Console.WriteLine($"Created DataBuildra project at {Path.GetFullPath(options.InitDirectory!)}.");
        return 0;
    }
    if (options.Command == "version") { Console.WriteLine("0.1.0-alpha.1"); return 0; }
    if (options.Command == "help") { CliOptions.WriteHelp(); return 0; }

    var nativeProject = File.Exists(Path.Combine(Path.GetFullPath(options.ProjectDirectory), "databuildra.yml"));
    var dbtProject = !nativeProject && File.Exists(Path.Combine(Path.GetFullPath(options.ProjectDirectory), "dbt_project.yml"))
        ? DbtProjectLoader.Load(options.ProjectDirectory, options.Target, options.AllowedEnvironmentVariables, options.ProfilesDirectory) : null;
    var project = dbtProject?.Project ?? ProjectLoader.Load(options.ProjectDirectory);
    var advancedDefinitions = nativeProject ? ProjectLoader.LoadAdvancedDefinitions(options.ProjectDirectory) : null;
    if (options.Command == "parse") { Write(options, new { project = project.Name, models = project.Models.Count }); return 0; }
    if (options.Command == "deps")
    {
        var packageLock = PackageResolver.ResolveAndWriteLock(project.Root);
        Write(options, new { status = "locked", packages = packageLock.Packages.Select(package => new { name = package.Name, version = package.Version, sha256 = package.Sha256 }) });
        return 0;
    }
    if (options.Command == "seed")
    {
        var seeds = Path.Combine(project.Root, "seeds");
        if (!Directory.Exists(seeds)) throw new CliArgumentException("Project has no seeds directory.");
        var files = Directory.EnumerateFiles(seeds, "*.csv", SearchOption.AllDirectories).OrderBy(path => path, StringComparer.Ordinal).ToArray();
        if (options.Apply)
        {
            var streamingProfile = ProjectLoader.LoadProfile(project, options.Target, options.ProfilesDirectory);
            var streamingConnection = Environment.GetEnvironmentVariable(streamingProfile.ConnectionStringEnv);
            if (string.IsNullOrWhiteSpace(streamingConnection)) throw new CliArgumentException($"Set environment variable {streamingProfile.ConnectionStringEnv}.");
            var streamingAdapter = adapters.Create(streamingProfile.Adapter, new AdapterFactoryOptions(streamingConnection, options.TimeoutSeconds ?? streamingProfile.TimeoutSeconds, streamingProfile.TrustCert));
            if (streamingAdapter is IStreamingSeedAdapter streaming)
            {
                var results = new List<object>();
                foreach (var file in files)
                {
                    var analysis = await SeedStreamingRuntime.AnalyzeAsync(project.Root, file, cancellation.Token);
                    await streaming.ReplaceSeedAsync(analysis.Name, analysis.Headers, analysis.Types, SeedCsv.ReadRowsAsync(project.Root, file, cancellation.Token), streamingProfile.Schema, cancellation.Token);
                    results.Add(new { analysis.Name, rows = analysis.RowCount, sha256 = analysis.Sha256 });
                }
                Write(options, new { status = "loaded", seeds = results }); return 0;
            }
        }
        var documents = new List<SeedDocument>();
        foreach (var file in files) documents.Add(await SeedCsv.ReadAsync(project.Root, file, cancellation.Token));
        if (!options.Apply) { Write(options, new { status = "validated", seeds = documents.Select(seed => new { seed.Name, rows = seed.Rows.Count, sha256 = seed.Sha256 }) }); return 0; }
        var seedProfile = ProjectLoader.LoadProfile(project, options.Target, options.ProfilesDirectory);
        var seedConnection = Environment.GetEnvironmentVariable(seedProfile.ConnectionStringEnv);
        if (string.IsNullOrWhiteSpace(seedConnection)) throw new CliArgumentException($"Set environment variable {seedProfile.ConnectionStringEnv}.");
        var seedAdapter = adapters.Create(seedProfile.Adapter, new AdapterFactoryOptions(seedConnection, options.TimeoutSeconds ?? seedProfile.TimeoutSeconds, seedProfile.TrustCert));
        if (seedAdapter is not ISeedAdapter seedExecutor) throw new CliArgumentException($"Seed execution is not operational for adapter '{seedAdapter.Name}' yet.");
        foreach (var document in documents) await seedExecutor.ReplaceSeedAsync(document, seedProfile.Schema, cancellation.Token);
        Write(options, new { status = "loaded", seeds = documents.Select(seed => new { seed.Name, rows = seed.Rows.Count, sha256 = seed.Sha256 }) }); return 0;
    }
    if (options.Command == "freshness")
    {
        var freshnessProfile = ProjectLoader.LoadProfile(project, options.Target, options.ProfilesDirectory);
        var freshnessConnection = Environment.GetEnvironmentVariable(freshnessProfile.ConnectionStringEnv);
        if (string.IsNullOrWhiteSpace(freshnessConnection)) throw new CliArgumentException($"Set environment variable {freshnessProfile.ConnectionStringEnv}.");
        var freshnessAdapter = adapters.Create(freshnessProfile.Adapter, new AdapterFactoryOptions(freshnessConnection, options.TimeoutSeconds ?? freshnessProfile.TimeoutSeconds, freshnessProfile.TrustCert));
        var checkedAt = DateTimeOffset.UtcNow;
        var results = new List<FreshnessResult>();
        foreach (var source in project.SourceDefinitions?.Values.Where(source => source.Freshness is not null) ?? [])
        {
            if (freshnessAdapter is not IFreshnessAdapter freshnessExecutor) throw new CliArgumentException($"Freshness execution is not operational for adapter '{freshnessAdapter.Name}' yet.");
            var loadedAt = await freshnessExecutor.GetFreshnessAsync(source, cancellation.Token);
            results.Add(FreshnessEvaluator.Evaluate(loadedAt, source.Freshness!, checkedAt));
        }
        Write(options, new { status = results.Any(result => result.Status == FreshnessStatus.Error) ? "error" : "ok", sources = results });
        return results.Any(result => result.Status == FreshnessStatus.Error) ? 1 : 0;
    }
    if (options.Command == "snapshot")
    {
        if (!options.Apply) { Write(options, new { status = "validated", snapshots = project.SnapshotDefinitions?.Keys ?? [] }); return 0; }
        var snapshotProfile = ProjectLoader.LoadProfile(project, options.Target, options.ProfilesDirectory);
        var snapshotConnection = Environment.GetEnvironmentVariable(snapshotProfile.ConnectionStringEnv);
        if (string.IsNullOrWhiteSpace(snapshotConnection)) throw new CliArgumentException($"Set environment variable {snapshotProfile.ConnectionStringEnv}.");
        var snapshotAdapter = adapters.Create(snapshotProfile.Adapter, new AdapterFactoryOptions(snapshotConnection, options.TimeoutSeconds ?? snapshotProfile.TimeoutSeconds, snapshotProfile.TrustCert));
        if (snapshotAdapter is not ISnapshotAdapter snapshotExecutor) throw new CliArgumentException($"Snapshot execution is not operational for adapter '{snapshotAdapter.Name}' yet.");
        foreach (var snapshot in project.SnapshotDefinitions?.Values ?? []) await snapshotExecutor.ApplySnapshotAsync(snapshot.Relation.Schema, snapshot.Relation.Name, snapshot.SourceSql, snapshot.UniqueKey, snapshot.ChangeColumn, snapshot.DeletePolicy, snapshot.Strategy, cancellation.Token);
        Write(options, new { status = "snapshotted", snapshots = project.SnapshotDefinitions?.Keys ?? [] }); return 0;
    }

    var deferredRelations = await StateSelection.ResolveDeferredAsync(project, options, cancellation.Token);
    var compileProfile = dbtProject?.Profile ?? ProjectLoader.LoadProfile(project, options.Target, options.ProfilesDirectory);
    var compilationSession = new CompilationSession(project, compileProfile.Adapter, deferredRelations, dbtProject?.Compilation, options.Command is "run" or "build", dbtProject?.ConfigurationFingerprint, options.Target ?? project.Profile);
    var compiledModels = compilationSession.Plan;
    // Deferred references are authorized external relations, not nodes to execute in this graph.
    if (deferredRelations.Count != 0)
        compiledModels = compiledModels.Select(model => model with { Dependencies = model.Dependencies.Where(dependency => !deferredRelations.ContainsKey(dependency)).ToArray() }).ToArray();
    var completePlan = DependencyGraph.Sort(compiledModels);
    if (advancedDefinitions is not null)
        GovernanceRuntime.ValidateAccess(advancedDefinitions, completePlan, project.Name);
    var modelSelect = options.Command == "build" ? options.Select.Where(selector => !BuildCommand.IsResourceSelector(selector)).ToArray() : options.Select;
    var modelExclude = options.Command == "build" ? options.Exclude.Where(selector => !BuildCommand.IsResourceSelector(selector)).ToArray() : options.Exclude;
    var stateSelection = await StateSelection.ResolveModifiedAsync(project, completePlan, modelSelect, modelExclude, options, cancellation.Token);
    modelSelect = modelSelect.Where(selector => !StateSelection.IsModifiedSelector(selector)).ToArray();
    var plan = CliSelection.Apply(completePlan, project.Name, modelSelect, modelExclude);
    if (stateSelection is not null) plan = plan.Where(model => stateSelection.Contains(model.Model.Name)).ToArray();
    if (options.Command == "build" && options.Select.Any(BuildCommand.IsResourceSelector) && modelSelect.Count == 0)
        plan = [];
    if (options.FullRefresh) plan = plan.Select(node => node.Model.Materialization == Materialization.Incremental ? node with { Model = node.Model with { Incremental = (node.Model.Incremental ?? IncrementalConfig.Append) with { FullRefresh = true } } } : node).ToArray();
    if (options.Command == "list") { foreach (var node in plan) Console.WriteLine(node.Model.Name); return 0; }
    if (options.Command == "plan") { foreach (var node in plan) Console.WriteLine($"{node.Model.Name} [{node.Model.Materialization}] <- {string.Join(", ", node.Dependencies)}"); return 0; }
    if (options.Command == "lineage")
    {
        Console.WriteLine("flowchart TD");
        foreach (var node in plan) { Console.WriteLine($"  n_{node.Model.Name}[{node.Model.Name}]"); foreach (var parent in node.Dependencies) Console.WriteLine($"  n_{parent} --> n_{node.Model.Name}"); }
        return 0;
    }

    var artifacts = new AtomicFileArtifactStore(Path.Combine(project.Root, "target"));
    if (options.Command == "docs")
    {
        await artifacts.WriteAsync(ArtifactBuilder.Lineage(project, plan), cancellation.Token);
        await artifacts.WriteAsync(ArtifactBuilder.Catalog(project), cancellation.Token);
        await artifacts.WriteAsync(ArtifactBuilder.Sources(project), cancellation.Token);
        await artifacts.WriteAsync(ArtifactBuilder.Freshness(project), cancellation.Token);
        await artifacts.WriteAsync(ArtifactBuilder.Documentation(project, plan), cancellation.Token);
        if (advancedDefinitions is not null) await artifacts.WriteAsync(ArtifactBuilder.Governance(JsonSerializer.Serialize(new { schema_version = ArtifactSchemas.Version, contracts = advancedDefinitions.Contracts, access = advancedDefinitions.Access, exposures = advancedDefinitions.Exposures, metrics = advancedDefinitions.Metrics })), cancellation.Token);
        Write(options, new { status = "generated", directory = "target/docs" });
        return 0;
    }
    if (options.Command == "compile")
    {
        foreach (var node in plan) await artifacts.WriteAsync(new ArtifactDocument($"compiled/{node.Model.Name}.sql", node.Sql), cancellation.Token);
        await artifacts.WriteAsync(ArtifactBuilder.Manifest(project, plan), cancellation.Token);
        if (advancedDefinitions is not null) await artifacts.WriteAsync(ArtifactBuilder.Governance(JsonSerializer.Serialize(new { schema_version = ArtifactSchemas.Version, contracts = advancedDefinitions.Contracts, access = advancedDefinitions.Access, exposures = advancedDefinitions.Exposures, metrics = advancedDefinitions.Metrics })), cancellation.Token);
        Write(options, new { status = "compiled", models = plan.Count, directory = "target/compiled" });
        return 0;
    }

    var profile = compileProfile;
    if (options.Command == "build" && project.Procedures is { Count: > 0 })
    {
        if (!options.AllowProcedures) throw new CliArgumentException("Procedures require --allow-procedures.");
        if (!string.Equals(profile.Adapter, "sqlserver", StringComparison.OrdinalIgnoreCase)) throw new CliArgumentException("Procedures require the SQL Server adapter.");
        if (options.Select.Count != 0 || options.Exclude.Count != 0) throw new CliArgumentException("Procedure builds do not support select or exclude.");
    }
    if (options.StoreFailures && !profile.AllowStoreFailures) throw new CliArgumentException("--store-failures requires allow_store_failures: true in the selected profile.");
    var connection = dbtProject?.ConnectionString ?? Environment.GetEnvironmentVariable(profile.ConnectionStringEnv);
    if (string.IsNullOrWhiteSpace(connection)) throw new CliArgumentException($"Set environment variable {profile.ConnectionStringEnv}.");
    var adapter = adapters.Create(profile.Adapter, new AdapterFactoryOptions(connection, options.TimeoutSeconds ?? profile.TimeoutSeconds, profile.TrustCert));
    if (options.Command == "debug") { await using var session = await adapter.OpenSessionAsync(cancellation.Token); Write(options, new { status = "ok", adapter = adapter.Name }); return 0; }
    if (adapter is not IDatabaseAdapter executionAdapter) throw new CliArgumentException($"Execution is not operational for adapter '{adapter.Name}' yet.");

    IReadOnlyList<NodeResult> result;
    if (options.Command == "build")
    {
        var hooks = project.OnRunStart?.Count > 0 || project.OnRunEnd?.Count > 0 ? executionAdapter as IHookExecutor ?? throw new CliArgumentException($"Adapter '{adapter.Name}' does not support hooks.") : null;
        if (hooks is not null) foreach (var hook in project.OnRunStart!) await hooks.ExecuteHookAsync(hook, cancellation.Token);
        result = await BuildCommand.RunAsync(project, plan, adapter, executionAdapter, profile.Schema, options, dbtProject?.Compilation, compilationSession.Plan, cancellation.Token);
        if (hooks is not null) foreach (var hook in project.OnRunEnd!) await hooks.ExecuteHookAsync(hook, cancellation.Token);
        if (advancedDefinitions is not null)
            await artifacts.WriteAsync(ArtifactBuilder.Governance(JsonSerializer.Serialize(new { schema_version = ArtifactSchemas.Version, contracts = advancedDefinitions.Contracts, access = advancedDefinitions.Access, exposures = advancedDefinitions.Exposures, metrics = advancedDefinitions.Metrics })), cancellation.Token);
        if (advancedDefinitions is not null && result.All(static node => node.Status == NodeStatus.Success))
            await GovernanceRuntime.ValidateContractsAsync(advancedDefinitions, plan, adapter, cancellation.Token);
    }
    else
    {
        Func<CompiledModel, CancellationToken, Task<CompiledModel>>? runtimeCompiler = options.Command == "run"
            ? async (node, token) =>
            {
                var compiled = (await ModelCompiler.CompileRuntimeAsync(project, adapter, options.Target ?? project.Profile, options.FullRefresh, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { node.Model.Name }, dbtProject?.Compilation, compilationSession.Plan, token)).Single();
                return node.Model.Incremental?.FullRefresh == true
                    ? compiled with { Model = compiled.Model with { Incremental = (compiled.Model.Incremental ?? IncrementalConfig.Append) with { FullRefresh = true } } }
                    : compiled;
            }
            : null;
        result = await new ExecutionEngine(executionAdapter).RunAsync(plan, new ExecutionOptions(options.Command == "run", options.Command == "test", options.Threads, options.FailFast, options.TimeoutSeconds is { } timeout ? TimeSpan.FromSeconds(timeout) : null, allowStoreFailures: options.StoreFailures, onRunStart: project.OnRunStart, onRunEnd: project.OnRunEnd), cancellation.Token, runtimeCompiler);
    }
    await artifacts.WriteAsync(ArtifactBuilder.RunResults(options.Command, result), cancellation.Token);
    if (options.Command == "run" && options.Select.Count == 0 && options.Exclude.Count == 0 && result.All(static node => node.Status == NodeStatus.Success))
        await StateSelection.WriteCurrentAsync(project, completePlan, profile.Adapter, cancellation.Token);
    if (options.LogFormat == "json") Write(options, result);
    else foreach (var node in result) Console.WriteLine($"{node.Status,-8} {node.Name} ({node.DurationMs} ms) {node.Error}");
    return result.Any(static node => node.Status != NodeStatus.Success) ? 1 : 0;
}
catch (OperationCanceledException) { Console.Error.WriteLine("Cancelled. Inspect database state before retrying."); return 130; }
catch (CliArgumentException e) { Console.Error.WriteLine(e.Message); return 2; }
catch (BuildException e) { Console.Error.WriteLine(e.Message); return 2; }
catch (FileNotFoundException e) { Console.Error.WriteLine($"Required runtime file was not found: {Path.GetFileName(e.FileName)}."); return 1; }
catch (Npgsql.PostgresException e) { Console.Error.WriteLine($"PostgreSQL error SQLSTATE {e.SqlState}: {e.MessageText}"); return 1; }
catch (Exception e) { Console.Error.WriteLine($"Unexpected error: {e.GetType().Name}. Details suppressed to avoid leaking credentials."); return 1; }

static void Write(CliOptions options, object value) => Console.WriteLine(JsonSerializer.Serialize(value));

internal sealed class CliArgumentException(string message) : Exception(message);

internal static class GovernanceRuntime
{
    public static void ValidateAccess(ProjectAdvancedDefinitions definitions, IReadOnlyList<CompiledModel> plan, string package)
    {
        foreach (var caller in plan)
        {
            var callerGroup = definitions.Access.TryGetValue(caller.Model.Name, out var callerRule) ? callerRule.Group : "default";
            foreach (var dependency in caller.Dependencies)
            {
                if (!definitions.Access.TryGetValue(dependency, out var target)) continue;
                var decision = AccessPolicy.Evaluate(new ReferenceContext(package, callerGroup), target);
                if (!decision.Allowed) throw new BuildException($"Access denied: model '{caller.Model.Name}' cannot reference '{dependency}'.");
            }
        }
    }

    public static async Task ValidateContractsAsync(ProjectAdvancedDefinitions definitions, IReadOnlyList<CompiledModel> plan, IDataBuildraAdapter adapter, CancellationToken cancellationToken)
    {
        if (definitions.Contracts.Count == 0) return;
        await using var session = await adapter.OpenSessionAsync(cancellationToken);
        foreach (var node in plan)
        {
            if (!definitions.Contracts.TryGetValue(node.Model.Name, out var versioned)) continue;
            var contract = ModelVersionResolver.Resolve(versioned, null, DateOnly.FromDateTime(DateTime.UtcNow)).Definition.Contract;
            var relation = await session.GetRelationAsync(new AdapterRelation(node.Model.Relation.Schema, node.Model.Relation.Name), cancellationToken)
                ?? throw new BuildException($"Contract validation could not find materialized relation '{node.Model.Relation.Sql}'.");
            var actual = relation.Columns.Select(column => new ContractColumn(column.Name, column.DataType, column.IsNullable)).ToArray();
            var violations = ModelContractValidator.Validate(contract, actual);
            if (violations.Length != 0)
                throw new BuildException($"Contract validation failed for model '{node.Model.Name}': {string.Join("; ", violations.Select(violation => violation.Message))}");
        }
    }
}

internal static class BuildCommand
{
    public static bool IsResourceSelector(string selector) => selector.StartsWith("seed:", StringComparison.OrdinalIgnoreCase) || selector.StartsWith("snapshot:", StringComparison.OrdinalIgnoreCase);

    public static async Task<IReadOnlyList<NodeResult>> RunAsync(Project project, IReadOnlyList<CompiledModel> models, IDataBuildraAdapter adapter, IDatabaseAdapter executionAdapter, string seedSchema, CliOptions options, DbtJinjaCompilationOptions? compilation, IReadOnlyList<CompiledModel> preparedPlan, CancellationToken cancellationToken)
    {
        var nodes = new List<BuildActionNode>();
        var seeds = Path.Combine(project.Root, "seeds");
        if (Directory.Exists(seeds))
            foreach (var file in Directory.EnumerateFiles(seeds, "*.csv", SearchOption.AllDirectories).OrderBy(path => path, StringComparer.Ordinal))
            {
                var document = await SeedCsv.ReadAsync(project.Root, file, cancellationToken);
                nodes.Add(new BuildActionNode($"seed:{document.Name}", [], token => ReplaceSeedAsync(adapter, document, seedSchema, token)));
            }
        foreach (var snapshot in (project.SnapshotDefinitions?.Values ?? Enumerable.Empty<SnapshotDefinition>()).OrderBy(snapshot => snapshot.Name, StringComparer.OrdinalIgnoreCase))
            nodes.Add(new BuildActionNode($"snapshot:{snapshot.Name}", snapshot.BuildDependencies ?? [], token => ApplySnapshotAsync(adapter, snapshot, token)));
        foreach (var model in models)
        {
            var modelName = $"model:{model.Model.Name}";
            nodes.Add(new BuildActionNode(modelName, model.Dependencies.Select(dependency => $"test:{dependency}").Concat(model.Model.BuildDependencies ?? []).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(), token => RunModelAsync(project, adapter, executionAdapter, model, true, false, options, compilation, preparedPlan, token)));
            nodes.Add(new BuildActionNode($"test:{model.Model.Name}", [modelName], token => RunModelAsync(project, adapter, executionAdapter, model, false, true, options, compilation, preparedPlan, token)));
        }
        foreach (var procedure in project.Procedures?.Values ?? Enumerable.Empty<ProjectProcedure>())
        {
            var dependencies = procedure.DependsOn.Select(name => new NodeId(project.Name, NodeKind.Model, name)).ToImmutableArray();
            var definition = new ProcedureDefinition(new AdapterRelation(procedure.Relation.Schema, procedure.Relation.Name), dependencies, []);
            nodes.Add(new BuildActionNode($"procedure:{procedure.Name}", procedure.DependsOn.Select(name => $"test:{name}").ToArray(), async token =>
                await ProcedureExecutor.ExecuteAsync(adapter, definition, ImmutableDictionary<string, TypedValue>.Empty,
                    new AdvancedExecutionPolicy(options.AllowProcedures, false), dependencies, token)));
        }
        var all = nodes.ToDictionary(node => node.Name, StringComparer.OrdinalIgnoreCase);
        var selected = SelectResourcesAndDependencies(all, options);
        return await BuildActionEngine.RunAsync(selected, options.Threads, options.FailFast, cancellationToken, options.TimeoutSeconds is { } seconds ? TimeSpan.FromSeconds(seconds) : null);
    }

    private static async Task RunModelAsync(Project project, IDataBuildraAdapter runtimeAdapter, IDatabaseAdapter adapter, CompiledModel model, bool materialize, bool test, CliOptions options, DbtJinjaCompilationOptions? compilation, IReadOnlyList<CompiledModel> preparedPlan, CancellationToken cancellationToken)
    {
        Func<CompiledModel, CancellationToken, Task<CompiledModel>>? runtimeCompiler = materialize
            ? async (node, token) => (await ModelCompiler.CompileRuntimeAsync(project, runtimeAdapter, options.Target ?? project.Profile, options.FullRefresh, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { node.Model.Name }, compilation, preparedPlan, token)).Single()
            : null;
        var result = AssertSingle(await new ExecutionEngine(adapter).RunAsync([model], new ExecutionOptions(materialize, test, 1, false, options.TimeoutSeconds is { } timeout ? TimeSpan.FromSeconds(timeout) : null, allowStoreFailures: options.StoreFailures), cancellationToken, runtimeCompiler));
        if (result.Status != NodeStatus.Success) throw new BuildException(result.Error ?? $"Build {result.Name} failed.");
    }

    private static NodeResult AssertSingle(IReadOnlyList<NodeResult> results) => results.Count == 1 ? results[0] : throw new BuildException("Model build action produced an invalid result.");
    private static BuildActionNode[] SelectResourcesAndDependencies(IReadOnlyDictionary<string, BuildActionNode> all, CliOptions options)
    {
        var selected = options.Select.Where(IsResourceSelector).ToArray();
        var excluded = options.Exclude.Where(IsResourceSelector).ToArray();
        var included = new HashSet<string>(all.Keys.Where(name => !IsResourceSelector(name) || selected.Length == 0 || selected.Any(selector => string.Equals(selector, name, StringComparison.OrdinalIgnoreCase))), StringComparer.OrdinalIgnoreCase);
        var pending = new Queue<string>(included.OrderBy(static name => name, StringComparer.OrdinalIgnoreCase));
        while (pending.TryDequeue(out var name))
            foreach (var dependency in all[name].Dependencies)
            {
                if (excluded.Any(selector => string.Equals(selector, dependency, StringComparison.OrdinalIgnoreCase))) throw new CliArgumentException($"Selected build resource {name} requires excluded dependency {dependency}.");
                if (included.Add(dependency)) pending.Enqueue(dependency);
            }
        return all.Values.Where(node => included.Contains(node.Name) && !excluded.Any(selector => string.Equals(selector, node.Name, StringComparison.OrdinalIgnoreCase))).OrderBy(node => node.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }
    private static Task ReplaceSeedAsync(IDataBuildraAdapter adapter, SeedDocument document, string schema, CancellationToken token) => adapter is ISeedAdapter seedExecutor ? seedExecutor.ReplaceSeedAsync(document, schema, token) : throw new BuildException($"Seed execution is not operational for adapter '{adapter.Name}'.");
    private static Task ApplySnapshotAsync(IDataBuildraAdapter adapter, SnapshotDefinition snapshot, CancellationToken token) => adapter is ISnapshotAdapter snapshotExecutor ? snapshotExecutor.ApplySnapshotAsync(snapshot.Relation.Schema, snapshot.Relation.Name, snapshot.SourceSql, snapshot.UniqueKey, snapshot.ChangeColumn, snapshot.DeletePolicy, snapshot.Strategy, token) : throw new BuildException($"Snapshot execution is not operational for adapter '{adapter.Name}'.");
}

internal sealed record CliOptions(string Command, string ProjectDirectory, string? ProfilesDirectory, string? Target, string StateVersion, string? DeferStateVersion, string? DeferManifestPath, IReadOnlyList<string> Select, IReadOnlyList<string> Exclude, IReadOnlySet<string> AllowedEnvironmentVariables, int Threads, int? TimeoutSeconds, bool FailFast, bool Apply, bool StoreFailures, bool FullRefresh, string LogFormat, string? InitDirectory, bool AllowProcedures = false)
{
    private static readonly HashSet<string> Commands = ["init", "debug", "parse", "compile", "plan", "run", "build", "test", "seed", "snapshot", "freshness", "deps", "docs", "list", "version", "lineage", "help"];
    public static CliOptions Parse(string[] args)
    {
        if (args.Length == 0 || args is ["--help"] or ["-h"]) return new("help", ".", null, null, "current", null, null, [], [], new HashSet<string>(StringComparer.Ordinal), 1, null, false, false, false, false, "text", null);
        if (args is ["--version"]) return new("version", ".", null, null, "current", null, null, [], [], new HashSet<string>(StringComparer.Ordinal), 1, null, false, false, false, false, "text", null);
        var command = args[0].ToLowerInvariant();
        if (!Commands.Contains(command)) throw new CliArgumentException("Unknown command; use --help.");
        string directory = ".", stateVersion = "current"; string? profilesDirectory = null, target = null, initDirectory = null, deferStateVersion = null, deferManifestPath = null;
        var select = new List<string>(); var exclude = new List<string>(); var allowedEnvironmentVariables = new HashSet<string>(StringComparer.Ordinal); var threads = 1; int? timeout = null; var failFast = false; var apply = false; var storeFailures = false; var fullRefresh = false; var allowProcedures = false; var format = "text";
        for (var index = 1; index < args.Length; index++)
        {
            var option = args[index];
            string Value() => ++index < args.Length ? args[index] : throw new CliArgumentException($"Missing value for {option}.");
            switch (option)
            {
                case "--project-dir": directory = Value(); break;
                case "--profiles-dir": profilesDirectory = Value(); break;
                case "--target": target = Value(); break;
                case "--state-version": stateVersion = Identifier.Require(Value()); break;
                case "--defer-state-version": deferStateVersion = Identifier.Require(Value()); break;
                case "--defer-manifest": deferManifestPath = Value(); break;
                case "--select": select.Add(Value()); break;
                case "--exclude": exclude.Add(Value()); break;
                case "--allow-env": allowedEnvironmentVariables.Add(Identifier.Require(Value())); break;
                case "--threads": if (!int.TryParse(Value(), out threads) || threads < 1) throw new CliArgumentException("--threads must be a positive integer."); break;
                case "--timeout": if (!int.TryParse(Value(), out var seconds) || seconds < 1) throw new CliArgumentException("--timeout must be a positive integer."); else timeout = seconds; break;
                case "--log-format": format = Value(); if (format is not ("text" or "json")) throw new CliArgumentException("--log-format must be text or json."); break;
                case "--fail-fast": failFast = true; break;
                case "--apply": apply = true; break;
                case "--store-failures": storeFailures = true; break;
                case "--full-refresh": fullRefresh = true; break;
                case "--allow-procedures": allowProcedures = true; break;
                default:
                    if (command == "init" && initDirectory is null && !option.StartsWith('-')) initDirectory = option;
                    else throw new CliArgumentException($"Unknown or incomplete option: {option}.");
                    break;
            }
        }
        if (command == "init" && initDirectory is null) throw new CliArgumentException("init requires a directory name.");
        if (command is "run" or "build" or "snapshot" && !apply) throw new CliArgumentException("Database writes require --apply. Use a disposable database.");
        if (command is not ("run" or "build" or "seed" or "snapshot") && apply) throw new CliArgumentException("--apply is only valid for run, build, seed or snapshot.");
        if (fullRefresh && command is not ("run" or "build")) throw new CliArgumentException("--full-refresh is only valid for run or build.");
        if (allowProcedures && command != "build") throw new CliArgumentException("--allow-procedures is only valid for build.");
        if (deferStateVersion is not null && deferManifestPath is not null) throw new CliArgumentException("Use either --defer-state-version or --defer-manifest, not both.");
        return new(command, directory, profilesDirectory, target, stateVersion, deferStateVersion, deferManifestPath, select, exclude, allowedEnvironmentVariables, threads, timeout, failFast, apply, storeFailures, fullRefresh, format, initDirectory, allowProcedures);
    }
    public static void WriteHelp() => Console.WriteLine("DataBuildra 0.1.0-alpha.1\nUsage: databuildra <init|debug|parse|compile|plan|run|build|test|seed|snapshot|freshness|deps|list|version> [options]\nOptions: --project-dir PATH --profiles-dir PATH --target NAME --select SELECTOR --exclude SELECTOR --allow-env NAME --state-version NAME --defer-state-version NAME --defer-manifest PATH --threads N --timeout SECONDS --fail-fast --store-failures --allow-procedures --log-format text|json\nstate:modified reads named local state snapshots. defer accepts either a named local snapshot or a supported dbt v12 manifest. run/build/seed/snapshot require --apply. Procedure builds also require --allow-procedures and SQL Server. compile/plan/parse/deps/list never connect to a database.");
}

internal static class StateSelection
{
    private const string CompilerVersion = "databuildra-0.1.0-alpha.1";
    public static bool IsModifiedSelector(string selector) => string.Equals(selector, "state:modified", StringComparison.OrdinalIgnoreCase);

    public static async Task<IReadOnlySet<string>?> ResolveModifiedAsync(Project project, IReadOnlyList<CompiledModel> completePlan, IReadOnlyList<string> select, IReadOnlyList<string> exclude, CliOptions options, CancellationToken cancellationToken)
    {
        if (select.Any(selector => selector.Contains("state:modified", StringComparison.OrdinalIgnoreCase) && !IsModifiedSelector(selector)) || exclude.Any(selector => selector.Contains("state:modified", StringComparison.OrdinalIgnoreCase)))
            throw new CliArgumentException("state:modified must be a standalone --select selector and cannot be excluded.");
        if (!select.Any(IsModifiedSelector)) return null;
        var store = new SqliteStateStore(Path.Combine(project.Root, "target", "state.db"));
        var prior = await store.ReadAsync(options.StateVersion, cancellationToken) ?? throw new CliArgumentException($"State snapshot '{options.StateVersion}' was not found in target/state.db.");
        var profile = ProjectLoader.LoadProfile(project, options.Target, options.ProfilesDirectory);
        var fingerprints = StatePlanner.Fingerprints(completePlan, project.Name, profile.Adapter, CompilerVersion);
        var nodes = completePlan.Select(model => new NodeId(project.Name, NodeKind.Model, model.Model.Name));
        return StatePlanner.Modified(prior, fingerprints, nodes).Select(node => node.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public static async Task<IReadOnlyDictionary<string, Relation>> ResolveDeferredAsync(Project project, CliOptions options, CancellationToken cancellationToken)
    {
        if (options.DeferManifestPath is not null)
        {
            var path = Path.GetFullPath(options.DeferManifestPath);
            var file = new FileInfo(path);
            if (!file.Exists || file.Length > 1_048_576 || file.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new CliArgumentException("Deferred dbt manifest is missing, linked or oversized.");
            try { return DbtArtifactImport.ReadDeferredModelRelations(await File.ReadAllTextAsync(path, cancellationToken)); }
            catch (BuildException exception) { throw new CliArgumentException($"Deferred dbt manifest is invalid: {exception.Message}"); }
        }
        if (options.DeferStateVersion is null) return new Dictionary<string, Relation>(StringComparer.OrdinalIgnoreCase);
        var store = new SqliteStateStore(Path.Combine(project.Root, "target", "state.db"));
        var state = await store.ReadAsync(options.DeferStateVersion, cancellationToken) ?? throw new CliArgumentException($"Deferred state snapshot '{options.DeferStateVersion}' was not found in target/state.db.");
        if (state.Relations is null || state.Relations.Count == 0) throw new CliArgumentException($"Deferred state snapshot '{options.DeferStateVersion}' contains no authorized relations.");
        return StatePlanner.DeferredModelRelations(state);
    }

    public static async Task WriteCurrentAsync(Project project, IReadOnlyList<CompiledModel> completePlan, string adapter, CancellationToken cancellationToken)
    {
        var nodes = completePlan.Select(model => new NodeId(project.Name, NodeKind.Model, model.Model.Name)).ToImmutableArray();
        var relations = completePlan.ToImmutableDictionary(model => new NodeId(project.Name, NodeKind.Model, model.Model.Name).Value, model => new StateRelation(model.Model.Relation.Schema, model.Model.Relation.Name), StringComparer.Ordinal);
        var snapshot = new StateSnapshot("current", nodes, StatePlanner.Fingerprints(completePlan, project.Name, adapter, CompilerVersion), relations);
        await new SqliteStateStore(Path.Combine(project.Root, "target", "state.db")).WriteAsync(snapshot, cancellationToken);
    }
}

internal static class CliSelection
{
    public static IReadOnlyList<CompiledModel> Apply(IReadOnlyList<CompiledModel> plan, string projectName, IReadOnlyList<string> select, IReadOnlyList<string> exclude)
    {
        var graph = DependencyGraph.Build(plan);
        var index = graph.Nodes.ToDictionary(static node => node.Model.Name, StringComparer.OrdinalIgnoreCase);
        var selected = select.Count == 0 ? new HashSet<string>(index.Keys, StringComparer.OrdinalIgnoreCase) : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var selector in select) Add(selector, projectName, graph, selected);
        var excluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var selector in exclude) Add(selector, projectName, graph, excluded);
        IncludeParents(selected, excluded, graph);
        selected.ExceptWith(excluded);
        return graph.Nodes.Where(node => selected.Contains(node.Model.Name)).ToArray();
    }
    private static void Add(string selector, string projectName, ModelGraph graph, HashSet<string> result)
    {
        HashSet<string>? matches = null;
        foreach (var term in selector.Split(',', StringSplitOptions.TrimEntries))
        {
            var upstream = term.StartsWith('+'); var downstream = term.EndsWith('+'); var expression = term.Trim('+');
            if (string.IsNullOrWhiteSpace(expression)) throw new CliArgumentException($"Unknown CLI selector: {selector}.");
            var termMatches = graph.Nodes.Where(node => Matches(node, projectName, expression)).Select(node => node.Model.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (termMatches.Count == 0) throw new CliArgumentException($"Unknown CLI selector: {term}.");
            if (upstream || downstream)
            {
                var expanded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var name in termMatches) AddWithDependencies(name, graph, expanded, upstream, downstream);
                termMatches = expanded;
            }
            if (matches is null) matches = termMatches; else matches.IntersectWith(termMatches);
        }
        foreach (var name in matches ?? []) result.Add(name);
    }
    private static bool Matches(CompiledModel node, string projectName, string selector) =>
        selector.StartsWith("path:", StringComparison.OrdinalIgnoreCase)
            ? string.Equals(node.Model.Path.Replace('\\', '/'), selector[5..].Replace('\\', '/'), StringComparison.OrdinalIgnoreCase)
            : selector.StartsWith("tag:", StringComparison.OrdinalIgnoreCase)
                ? node.Model.Tags?.Contains(selector[4..], StringComparer.OrdinalIgnoreCase) == true
                : selector.StartsWith("fqn:", StringComparison.OrdinalIgnoreCase)
                    ? string.Equals($"{projectName}.model.{node.Model.Name}", selector[4..], StringComparison.OrdinalIgnoreCase)
            : string.Equals(node.Model.Name, selector, StringComparison.OrdinalIgnoreCase);
    private static void AddWithDependencies(string name, ModelGraph graph, HashSet<string> result, bool upstream, bool downstream)
    {
        if (!result.Add(name)) return;
        if (upstream) foreach (var parent in graph.Parents[name]) AddWithDependencies(parent, graph, result, true, false);
        if (downstream) foreach (var child in graph.Children[name]) AddWithDependencies(child, graph, result, false, true);
    }
    private static void IncludeParents(HashSet<string> selected, HashSet<string> excluded, ModelGraph graph)
    {
        var pending = new Queue<string>(selected.OrderBy(static name => name, StringComparer.OrdinalIgnoreCase));
        while (pending.TryDequeue(out var name))
            foreach (var parent in graph.Parents[name])
            {
                if (excluded.Contains(parent)) throw new CliArgumentException($"Selected model {name} requires an excluded dependency: {parent}.");
                if (selected.Add(parent)) pending.Enqueue(parent);
            }
    }
}

internal static class ProjectInitializer
{
    public static void Create(string directory)
    {
        var root = Path.GetFullPath(directory);
        if (Directory.Exists(root) || File.Exists(root)) throw new CliArgumentException("init destination already exists.");
        Directory.CreateDirectory(Path.Combine(root, "models", "staging"));
        File.WriteAllText(Path.Combine(root, "databuildra.yml"), "name: sample\nconfig_version: 1\nprofile: warehouse\nmodels:\n  staging: {schema: staging, materialized: view}\n");
        File.WriteAllText(Path.Combine(root, "profiles.yml"), "warehouse:\n  target: dev\n  outputs:\n    dev:\n      adapter: sqlserver\n      connection_string_env: DATABUILDRA_CONNECTION_STRING\n      timeout_seconds: 60\n");
        File.WriteAllText(Path.Combine(root, "models", "staging", "example.sql"), "SELECT 1 AS id\n");
    }
}

internal sealed record SeedAnalysis(string Name, IReadOnlyList<string> Headers, IReadOnlyList<string> Types, int RowCount, string Sha256);

internal static class SeedStreamingRuntime
{
    public static async Task<SeedAnalysis> AnalyzeAsync(string root, string file, CancellationToken cancellationToken)
    {
        var headers = await SeedCsv.ReadHeadersAsync(root, file, cancellationToken);
        var accumulator = new SeedTypeAccumulator(headers.Count); var count = 0;
        await foreach (var row in SeedCsv.ReadRowsAsync(root, file, cancellationToken)) { accumulator.Add(row); count++; }
        await using var stream = File.OpenRead(file);
        var hash = await SHA256.HashDataAsync(stream, cancellationToken);
        return new SeedAnalysis(Identifier.Require(Path.GetFileNameWithoutExtension(file)), headers, accumulator.Types, count, Convert.ToHexString(hash).ToLowerInvariant());
    }
}
