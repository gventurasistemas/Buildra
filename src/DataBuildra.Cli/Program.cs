using System.Text.Json;
using DataBuildra.Adapters.Abstractions;
using DataBuildra.Adapters.DuckDb;
using DataBuildra.Adapters.PostgreSql;
using DataBuildra.Adapters.SqlServer;
using DataBuildra.Artifacts;
using DataBuildra.Compiler;
using DataBuildra.Core;
using DataBuildra.Engine;
using DataBuildra.Graph;
using DataBuildra.Loader;

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancellation.Cancel(); };
var adapters = new AdapterRegistry([new SqlServerAdapterFactory(), new PostgreSqlAdapterFactory(), new DuckDbAdapterFactory()]);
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

    var project = ProjectLoader.Load(options.ProjectDirectory);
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
        var documents = new List<SeedDocument>();
        foreach (var file in Directory.EnumerateFiles(seeds, "*.csv", SearchOption.TopDirectoryOnly)) documents.Add(await SeedCsv.ReadAsync(project.Root, file, cancellation.Token));
        if (!options.Apply) { Write(options, new { status = "validated", seeds = documents.Select(seed => new { seed.Name, rows = seed.Rows.Count, sha256 = seed.Sha256 }) }); return 0; }
        var seedProfile = ProjectLoader.LoadProfile(project, options.Target, options.ProfilesDirectory);
        var seedConnection = Environment.GetEnvironmentVariable(seedProfile.ConnectionStringEnv);
        if (string.IsNullOrWhiteSpace(seedConnection)) throw new CliArgumentException($"Set environment variable {seedProfile.ConnectionStringEnv}.");
        var seedAdapter = adapters.Create(seedProfile.Adapter, new AdapterFactoryOptions(seedConnection, options.TimeoutSeconds ?? seedProfile.TimeoutSeconds, seedProfile.TrustCert));
        foreach (var document in documents)
            switch (seedAdapter)
            {
                case SqlServerAdapter sqlServerSeedAdapter: await sqlServerSeedAdapter.ReplaceSeedAsync(document, seedProfile.Schema, cancellation.Token); break;
                case DuckDbAdapter duckDbSeedAdapter: await duckDbSeedAdapter.ReplaceSeedAsync(document, seedProfile.Schema, cancellation.Token); break;
                case PostgreSqlAdapter postgreSqlSeedAdapter: await postgreSqlSeedAdapter.ReplaceSeedAsync(document, seedProfile.Schema, cancellation.Token); break;
                default: throw new CliArgumentException($"Seed execution is not operational for adapter '{seedAdapter.Name}' yet.");
            }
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
            var loadedAt = freshnessAdapter switch
            {
                SqlServerAdapter sqlServer => await sqlServer.GetFreshnessAsync(source, cancellation.Token),
                DuckDbAdapter duckDb => await duckDb.GetFreshnessAsync(source, cancellation.Token),
                PostgreSqlAdapter postgreSql => await postgreSql.GetFreshnessAsync(source, cancellation.Token),
                _ => throw new CliArgumentException($"Freshness execution is not operational for adapter '{freshnessAdapter.Name}' yet.")
            };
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
        foreach (var snapshot in project.SnapshotDefinitions?.Values ?? [])
            switch (snapshotAdapter)
            {
                case DuckDbAdapter duckDb: await duckDb.ApplySnapshotAsync(snapshot.Relation.Schema, snapshot.Relation.Name, snapshot.SourceSql, snapshot.UniqueKey, snapshot.ChangeColumn, snapshot.DeletePolicy, cancellation.Token, snapshot.Strategy); break;
                case PostgreSqlAdapter postgreSql: await postgreSql.ApplySnapshotAsync(snapshot.Relation.Schema, snapshot.Relation.Name, snapshot.SourceSql, snapshot.UniqueKey, snapshot.ChangeColumn, snapshot.DeletePolicy, snapshot.Strategy, cancellation.Token); break;
                default: throw new CliArgumentException($"Snapshot execution is not operational for adapter '{snapshotAdapter.Name}' yet.");
            }
        Write(options, new { status = "snapshotted", snapshots = project.SnapshotDefinitions?.Keys ?? [] }); return 0;
    }

    var completePlan = DependencyGraph.Sort(ModelCompiler.Compile(project));
    var plan = CliSelection.Apply(completePlan, project.Name, options.Select, options.Exclude);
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
        await artifacts.WriteAsync(ArtifactBuilder.Freshness(project), cancellation.Token);
        await artifacts.WriteAsync(ArtifactBuilder.Documentation(project, plan), cancellation.Token);
        Write(options, new { status = "generated", directory = "target/docs" });
        return 0;
    }
    if (options.Command == "compile")
    {
        foreach (var node in plan) await artifacts.WriteAsync(new ArtifactDocument($"compiled/{node.Model.Name}.sql", node.Sql), cancellation.Token);
        await artifacts.WriteAsync(ArtifactBuilder.Manifest(project, plan), cancellation.Token);
        Write(options, new { status = "compiled", models = plan.Count, directory = "target/compiled" });
        return 0;
    }

    var profile = ProjectLoader.LoadProfile(project, options.Target, options.ProfilesDirectory);
    if (options.StoreFailures && !profile.AllowStoreFailures) throw new CliArgumentException("--store-failures requires allow_store_failures: true in the selected profile.");
    var connection = Environment.GetEnvironmentVariable(profile.ConnectionStringEnv);
    if (string.IsNullOrWhiteSpace(connection)) throw new CliArgumentException($"Set environment variable {profile.ConnectionStringEnv}.");
    var adapter = adapters.Create(profile.Adapter, new AdapterFactoryOptions(connection, options.TimeoutSeconds ?? profile.TimeoutSeconds, profile.TrustCert));
    if (options.Command == "debug") { await using var session = await adapter.OpenSessionAsync(cancellation.Token); Write(options, new { status = "ok", adapter = adapter.Name }); return 0; }
    if (adapter is not IDatabaseAdapter executionAdapter) throw new CliArgumentException($"Execution is not operational for adapter '{adapter.Name}' yet.");

    var result = await new ExecutionEngine(executionAdapter).RunAsync(plan, new ExecutionOptions(options.Command is "run" or "build", options.Command is "test" or "build", options.Threads, options.FailFast, options.TimeoutSeconds is { } timeout ? TimeSpan.FromSeconds(timeout) : null, allowStoreFailures: options.StoreFailures), cancellation.Token);
    await artifacts.WriteAsync(ArtifactBuilder.RunResults(options.Command, result), cancellation.Token);
    if (options.LogFormat == "json") Write(options, result);
    else foreach (var node in result) Console.WriteLine($"{node.Status,-8} {node.Name} ({node.DurationMs} ms) {node.Error}");
    return result.Any(static node => node.Status != NodeStatus.Success) ? 1 : 0;
}
catch (OperationCanceledException) { Console.Error.WriteLine("Cancelled. Inspect database state before retrying."); return 130; }
catch (CliArgumentException e) { Console.Error.WriteLine(e.Message); return 2; }
catch (BuildException e) { Console.Error.WriteLine(e.Message); return 2; }
catch (FileNotFoundException e) { Console.Error.WriteLine($"Required runtime file was not found: {Path.GetFileName(e.FileName)}."); return 1; }
catch (Exception e) { Console.Error.WriteLine($"Unexpected error: {e.GetType().Name}. Details suppressed to avoid leaking credentials."); return 1; }

static void Write(CliOptions options, object value) => Console.WriteLine(JsonSerializer.Serialize(value));

internal sealed class CliArgumentException(string message) : Exception(message);

internal sealed record CliOptions(string Command, string ProjectDirectory, string? ProfilesDirectory, string? Target, IReadOnlyList<string> Select, IReadOnlyList<string> Exclude, int Threads, int? TimeoutSeconds, bool FailFast, bool Apply, bool StoreFailures, bool FullRefresh, string LogFormat, string? InitDirectory)
{
    private static readonly HashSet<string> Commands = ["init", "debug", "parse", "compile", "plan", "run", "build", "test", "seed", "snapshot", "freshness", "deps", "docs", "list", "version", "lineage", "help"];
    public static CliOptions Parse(string[] args)
    {
        if (args.Length == 0 || args is ["--help"] or ["-h"]) return new("help", ".", null, null, [], [], 1, null, false, false, false, false, "text", null);
        if (args is ["--version"]) return new("version", ".", null, null, [], [], 1, null, false, false, false, false, "text", null);
        var command = args[0].ToLowerInvariant();
        if (!Commands.Contains(command)) throw new CliArgumentException("Unknown command; use --help.");
        string directory = "."; string? profilesDirectory = null, target = null, initDirectory = null;
        var select = new List<string>(); var exclude = new List<string>(); var threads = 1; int? timeout = null; var failFast = false; var apply = false; var storeFailures = false; var fullRefresh = false; var format = "text";
        for (var index = 1; index < args.Length; index++)
        {
            var option = args[index];
            string Value() => ++index < args.Length ? args[index] : throw new CliArgumentException($"Missing value for {option}.");
            switch (option)
            {
                case "--project-dir": directory = Value(); break;
                case "--profiles-dir": profilesDirectory = Value(); break;
                case "--target": target = Value(); break;
                case "--select": select.Add(Value()); break;
                case "--exclude": exclude.Add(Value()); break;
                case "--threads": if (!int.TryParse(Value(), out threads) || threads < 1) throw new CliArgumentException("--threads must be a positive integer."); break;
                case "--timeout": if (!int.TryParse(Value(), out var seconds) || seconds < 1) throw new CliArgumentException("--timeout must be a positive integer."); else timeout = seconds; break;
                case "--log-format": format = Value(); if (format is not ("text" or "json")) throw new CliArgumentException("--log-format must be text or json."); break;
                case "--fail-fast": failFast = true; break;
                case "--apply": apply = true; break;
                case "--store-failures": storeFailures = true; break;
                case "--full-refresh": fullRefresh = true; break;
                default:
                    if (command == "init" && initDirectory is null && !option.StartsWith('-')) initDirectory = option;
                    else throw new CliArgumentException($"Unknown or incomplete option: {option}.");
                    break;
            }
        }
        if (command == "init" && initDirectory is null) throw new CliArgumentException("init requires a directory name.");
        if (command is "run" or "build" or "seed" or "snapshot" && !apply) throw new CliArgumentException("Database writes require --apply. Use a disposable database.");
        if (command is not ("run" or "build" or "seed" or "snapshot") && apply) throw new CliArgumentException("--apply is only valid for run, build, seed or snapshot.");
        if (fullRefresh && command is not ("run" or "build")) throw new CliArgumentException("--full-refresh is only valid for run or build.");
        return new(command, directory, profilesDirectory, target, select, exclude, threads, timeout, failFast, apply, storeFailures, fullRefresh, format, initDirectory);
    }
    public static void WriteHelp() => Console.WriteLine("DataBuildra 0.1.0-alpha.1\nUsage: databuildra <init|debug|parse|compile|plan|run|build|test|seed|snapshot|freshness|deps|list|version> [options]\nOptions: --project-dir PATH --profiles-dir PATH --target NAME --select SELECTOR --exclude SELECTOR --threads N --timeout SECONDS --fail-fast --store-failures --log-format text|json\nrun/build/seed/snapshot require --apply. compile/plan/parse/deps/list never connect to a database.");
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
