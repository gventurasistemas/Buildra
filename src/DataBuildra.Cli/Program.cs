using System.Text.Json;
using DataBuildra.Adapters.SqlServer;
using DataBuildra.Artifacts;
using DataBuildra.Compiler;
using DataBuildra.Core;
using DataBuildra.Engine;
using DataBuildra.Graph;
using DataBuildra.Loader;

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancellation.Cancel(); };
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
        var seedAdapter = new SqlServerAdapter(seedConnection, options.TimeoutSeconds ?? seedProfile.TimeoutSeconds, seedProfile.TrustCert);
        foreach (var document in documents) await seedAdapter.ReplaceSeedAsync(document, "buildra_analytics", cancellation.Token);
        Write(options, new { status = "loaded", seeds = documents.Select(seed => new { seed.Name, rows = seed.Rows.Count, sha256 = seed.Sha256 }) }); return 0;
    }

    var completePlan = DependencyGraph.Sort(ModelCompiler.Compile(project));
    var plan = CliSelection.Apply(completePlan, options.Select, options.Exclude);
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
    var adapter = new SqlServerAdapter(connection, options.TimeoutSeconds ?? profile.TimeoutSeconds, profile.TrustCert);
    if (options.Command == "debug") { await adapter.CheckConnectionAsync(cancellation.Token); Write(options, new { status = "ok", adapter = adapter.Name }); return 0; }

    var result = await new ExecutionEngine(adapter).RunAsync(plan, new ExecutionOptions(options.Command is "run" or "build", options.Command is "test" or "build", options.Threads, options.FailFast, options.TimeoutSeconds is { } timeout ? TimeSpan.FromSeconds(timeout) : null, allowStoreFailures: options.StoreFailures), cancellation.Token);
    await artifacts.WriteAsync(ArtifactBuilder.RunResults(options.Command, result), cancellation.Token);
    if (options.LogFormat == "json") Write(options, result);
    else foreach (var node in result) Console.WriteLine($"{node.Status,-8} {node.Name} ({node.DurationMs} ms) {node.Error}");
    return result.Any(static node => node.Status != NodeStatus.Success) ? 1 : 0;
}
catch (OperationCanceledException) { Console.Error.WriteLine("Cancelled. Inspect database state before retrying."); return 130; }
catch (CliArgumentException e) { Console.Error.WriteLine(e.Message); return 2; }
catch (BuildException e) { Console.Error.WriteLine(e.Message); return 2; }
catch (Exception e) { Console.Error.WriteLine($"Unexpected error: {e.GetType().Name}. Details suppressed to avoid leaking credentials."); return 1; }

static void Write(CliOptions options, object value) => Console.WriteLine(JsonSerializer.Serialize(value));

internal sealed class CliArgumentException(string message) : Exception(message);

internal sealed record CliOptions(string Command, string ProjectDirectory, string? ProfilesDirectory, string? Target, IReadOnlyList<string> Select, IReadOnlyList<string> Exclude, int Threads, int? TimeoutSeconds, bool FailFast, bool Apply, bool StoreFailures, bool FullRefresh, string LogFormat, string? InitDirectory)
{
    private static readonly HashSet<string> Commands = ["init", "debug", "parse", "compile", "plan", "run", "build", "test", "seed", "deps", "docs", "list", "version", "lineage", "help"];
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
        if (command is "run" or "build" or "seed" && !apply) throw new CliArgumentException("Database writes require --apply. Use a disposable database.");
        if (command is not ("run" or "build" or "seed") && apply) throw new CliArgumentException("--apply is only valid for run, build or seed.");
        if (fullRefresh && command is not ("run" or "build")) throw new CliArgumentException("--full-refresh is only valid for run or build.");
        return new(command, directory, profilesDirectory, target, select, exclude, threads, timeout, failFast, apply, storeFailures, fullRefresh, format, initDirectory);
    }
    public static void WriteHelp() => Console.WriteLine("DataBuildra 0.1.0-alpha.1\nUsage: databuildra <init|debug|parse|compile|plan|run|build|test|seed|deps|list|version> [options]\nOptions: --project-dir PATH --profiles-dir PATH --target NAME --select SELECTOR --exclude SELECTOR --threads N --timeout SECONDS --fail-fast --store-failures --log-format text|json\nrun/build/seed require --apply. compile/plan/parse/deps/list never connect to a database.");
}

internal static class CliSelection
{
    public static IReadOnlyList<CompiledModel> Apply(IReadOnlyList<CompiledModel> plan, IReadOnlyList<string> select, IReadOnlyList<string> exclude)
    {
        var graph = DependencyGraph.Build(plan);
        var index = graph.Nodes.ToDictionary(static node => node.Model.Name, StringComparer.OrdinalIgnoreCase);
        var selected = select.Count == 0 ? new HashSet<string>(index.Keys, StringComparer.OrdinalIgnoreCase) : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var selector in select) Add(selector, graph, selected);
        var excluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var selector in exclude) Add(selector, graph, excluded);
        foreach (var name in selected) if (graph.Parents[name].Any(excluded.Contains)) throw new CliArgumentException($"Selected model {name} requires an excluded dependency.");
        selected.ExceptWith(excluded);
        return graph.Nodes.Where(node => selected.Contains(node.Model.Name)).ToArray();
    }
    private static void Add(string selector, ModelGraph graph, ISet<string> result)
    {
        var upstream = selector.StartsWith('+'); var downstream = selector.EndsWith('+'); var name = selector.Trim('+');
        if (string.IsNullOrWhiteSpace(name) || !graph.Parents.ContainsKey(name)) throw new CliArgumentException($"Unknown CLI selector: {selector}.");
        AddWithDependencies(name, graph, result, upstream, downstream);
    }
    private static void AddWithDependencies(string name, ModelGraph graph, ISet<string> result, bool upstream, bool downstream)
    {
        if (!result.Add(name)) return;
        if (upstream) foreach (var parent in graph.Parents[name]) AddWithDependencies(parent, graph, result, true, false);
        if (downstream) foreach (var child in graph.Children[name]) AddWithDependencies(child, graph, result, false, true);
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
