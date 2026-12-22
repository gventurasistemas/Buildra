using System.Collections.Immutable;
using DataBuildra.Advanced;
using DataBuildra.Core;
using DataBuildra.Sdk;
using YamlDotNet.RepresentationModel;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;
namespace DataBuildra.Loader;
public sealed class ProjectLoader : IProjectLoader
{
    public static ProjectAdvancedDefinitions LoadAdvancedDefinitions(string directory)
    {
        var root = Path.GetFullPath(directory);
        var path = Path.Combine(root, "databuildra.yml");
        ValidateProjectKeys(path);
        var config = Yaml<ProjectConfig>(path);
        var definitions = new Dictionary<string, VersionedModelDefinition>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, contract) in config.Contracts)
        {
            var versions = (contract.Versions ?? []).Select(version =>
            {
                var columns = (version.Columns ?? []).Select(column => new ContractColumn(
                    Identifier.Require(column.Name ?? ""), column.DataType ?? throw new BuildException("Contract column data_type is required."), column.Nullable)).ToArray();
                return new ModelVersionDefinition(string.IsNullOrWhiteSpace(version.Version) ? throw new BuildException("Contract version is required.") : version.Version,
                    new ModelContract(contract.Enforced, columns), version.DeprecatedAfter);
            }).ToArray();
            if (versions.Length == 0 || versions.Select(version => version.Version).Distinct(StringComparer.Ordinal).Count() != versions.Length)
                throw new BuildException($"Contract '{name}' must declare unique versions.");
            var latest = contract.Latest ?? throw new BuildException($"Contract '{name}' requires latest.");
            if (!versions.Any(version => string.Equals(version.Version, latest, StringComparison.Ordinal)))
                throw new BuildException($"Contract '{name}' latest version is not declared.");
            definitions.Add(Identifier.Require(name), new VersionedModelDefinition(config.Name, Identifier.Require(name), latest, versions));
        }
        var access = new Dictionary<string, GovernedModel>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, rule) in config.Access)
        {
            var model = Identifier.Require(name);
            var accessKind = rule.Level?.ToLowerInvariant() switch
            {
                "private" => ResourceAccess.Private,
                "protected" => ResourceAccess.Protected,
                "public" => ResourceAccess.Public,
                _ => throw new BuildException($"Access rule for '{model}' must be private, protected or public.")
            };
            access.Add(model, new GovernedModel(new NodeId(config.Name, NodeKind.Model, model), Identifier.Require(rule.Group ?? "default"), accessKind));
        }
        var modelNames = Directory.EnumerateFiles(Path.Combine(root, "models"), "*.sql", SearchOption.AllDirectories)
            .Select(path => Path.GetFileNameWithoutExtension(path)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var exposures = new Dictionary<string, ExposureDefinition>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, exposure) in config.Exposures)
        {
            var kind = exposure.Kind?.ToLowerInvariant() switch
            {
                "dashboard" => ExposureKind.Dashboard,
                "notebook" => ExposureKind.Notebook,
                "application" => ExposureKind.Application,
                "analysis" => ExposureKind.Analysis,
                _ => throw new BuildException($"Exposure '{name}' has an invalid kind.")
            };
            if (!Uri.TryCreate(exposure.Url, UriKind.Absolute, out var url) || url.Scheme is not ("http" or "https"))
                throw new BuildException($"Exposure '{name}' requires an absolute http(s) URL.");
            var dependencies = (exposure.DependsOn ?? []).Select(Identifier.Require).ToArray();
            if (dependencies.Any(dependency => !modelNames.Contains(dependency)))
                throw new BuildException($"Exposure '{name}' has an unknown model dependency.");
            exposures.Add(Identifier.Require(name), new ExposureDefinition(name, kind,
                new ResourceOwner(exposure.OwnerName ?? "", exposure.OwnerEmail ?? ""), url,
                dependencies.Select(model => new NodeId(config.Name, NodeKind.Model, model)).ToArray()));
        }
        var metrics = new Dictionary<string, MetricDefinition>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, metric) in config.Metrics)
        {
            var metricName = Identifier.Require(name);
            var model = Identifier.Require(metric.Model ?? "");
            var measure = Identifier.Require(metric.Measure ?? "");
            if (!modelNames.Contains(model)) throw new BuildException($"Metric '{metricName}' references an unknown model.");
            metrics.Add(metricName, new MetricDefinition(metricName, model, measure));
        }
        return new ProjectAdvancedDefinitions(definitions, access, exposures, metrics);
    }
    private static IDeserializer Reader() => new DeserializerBuilder()
        .WithNamingConvention(UnderscoredNamingConvention.Instance)
        .WithDuplicateKeyChecking()
        .Build();
    private static string Read(string path)
    {
        var file = new FileInfo(path);
        if (!file.Exists || file.Length > 1_048_576 || file.Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new BuildException($"Missing, linked or oversized file: {Path.GetFileName(path)}");
        return File.ReadAllText(path);
    }
    private static T Yaml<T>(string path) where T : class
    {
        try { return Reader().Deserialize<T>(Read(path)) ?? throw new BuildException("Empty YAML file."); }
        catch (YamlDotNet.Core.YamlException) { throw new BuildException($"Invalid YAML: {Path.GetFileName(path)}"); }
    }
    private static void ValidateProjectKeys(string path)
    {
        try
        {
            var stream = new YamlStream();
            using var reader = new StringReader(Read(path));
            stream.Load(reader);
            if (stream.Documents.Count != 1 || stream.Documents[0].RootNode is not YamlMappingNode root)
                throw new BuildException("Project configuration must be a YAML mapping.");

            var allowed = new HashSet<string>(StringComparer.Ordinal)
                { "name", "config_version", "profile", "defaults", "models", "model_overrides", "sources", "model_tests", "snapshots", "on_run_start", "on_run_end", "procedures", "contracts", "access", "exposures", "metrics" };
            foreach (var key in root.Children.Keys.OfType<YamlScalarNode>().Select(node => node.Value))
                if (key is null || !allowed.Contains(key))
                    throw new BuildException($"Invalid YAML: {Path.GetFileName(path)}");
        }
        catch (YamlDotNet.Core.YamlException)
        {
            throw new BuildException($"Invalid YAML: {Path.GetFileName(path)}");
        }
    }
    public static Project Load(string directory)
    {
        var root = Path.GetFullPath(directory);
        if (!Directory.Exists(root) || new DirectoryInfo(root).Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new BuildException("Missing or linked project directory.");
        var configPath = Path.Combine(root, "databuildra.yml");
        ValidateProjectKeys(configPath);
        var config = Yaml<ProjectConfig>(configPath);
        if (config.ConfigVersion != 1) throw new BuildException("Only config_version: 1 is supported.");
        Identifier.Require(config.Name); Identifier.Require(config.Profile);
        var sources = new Dictionary<string, Relation>(StringComparer.OrdinalIgnoreCase);
        var sourceDefinitions = new Dictionary<string, SourceDefinition>(StringComparer.OrdinalIgnoreCase);
        foreach (var (group, source) in config.Sources)
        {
            if (source.Hooks.Count != 0)
                throw new BuildException("Source hooks are not supported; sources are read-only.");
            foreach (var (name, table) in source.Tables)
            {
                var key = $"{Identifier.Require(group)}.{Identifier.Require(name)}";
                var relation = new Relation(Identifier.Require(source.Schema), Identifier.Require(table));
                sources.Add(key, relation);
                source.Freshness.TryGetValue(name, out var freshness);
                source.Columns.TryGetValue(name, out var columns);
                source.Owners.TryGetValue(name, out var owner);
                sourceDefinitions.Add(key, new SourceDefinition(key, relation, CreateFreshness(freshness), columns, owner));
            }
        }
        var modelRoot = Path.Combine(root, "models");
        if (!Directory.Exists(modelRoot) || new DirectoryInfo(modelRoot).Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new BuildException("Missing or linked models directory.");
        var definitions = new List<Model>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var relations = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var files = Directory.EnumerateFiles(modelRoot, "*.sql", new EnumerationOptions
            { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint, MaxRecursionDepth = 32, IgnoreInaccessible = false })
            .OrderBy(p => p, StringComparer.Ordinal);
        foreach (var path in files)
        {
            var name = Identifier.Require(Path.GetFileNameWithoutExtension(path));
            if (!names.Add(name)) throw new BuildException($"Duplicate model: {name}");
            var relative = Path.GetRelativePath(modelRoot, path).Replace('\\', '/');
            var group = relative.Split('/')[0];
            var folder = config.Models.TryGetValue(group, out var configuredFolder) ? configuredFolder : new FolderConfig();
            var modelOverride = config.ModelOverrides.TryGetValue(name, out var configuredModel) ? configuredModel : new FolderConfig();
            config.ModelTests.TryGetValue(name, out var tests);
            var schema = modelOverride.Schema ?? folder.Schema ?? config.Defaults.Schema ?? "analytics";
            var materialized = modelOverride.Materialized ?? folder.Materialized ?? config.Defaults.Materialized ?? "view";
            var relation = new Relation(Identifier.Require(schema), name);
            if (!relations.Add(relation.Sql) || sources.Values.Any(s => string.Equals(s.Sql, relation.Sql, StringComparison.OrdinalIgnoreCase)))
                throw new BuildException($"Relation collision: {relation.Sql}");
            var materialization = materialized switch { "view" => Materialization.View, "table" => Materialization.Table, "ephemeral" => Materialization.Ephemeral, "incremental" => Materialization.Incremental,
                _ => throw new BuildException($"Unsupported materialization for {name}.") };
            var dataTests = (tests ?? []).Select(t => CreateTest(t)).ToArray();
            var incremental = materialization == Materialization.Incremental ? new IncrementalConfig(modelOverride.UniqueKey ?? folder.UniqueKey ?? config.Defaults.UniqueKey ?? [], ParseStrategy(modelOverride.IncrementalStrategy ?? folder.IncrementalStrategy ?? config.Defaults.IncrementalStrategy)) : null;
            definitions.Add(new(name, "models/" + relative, relation, materialization, Read(path), dataTests, incremental, BuildDependencies: ValidateBuildDependencies(modelOverride.DependsOn ?? folder.DependsOn)));
        }
        if (definitions.Count == 0) throw new BuildException("No SQL models found.");
        if (config.ModelTests.Keys.Any(k => !names.Contains(k))) throw new BuildException("Tests reference an unknown model.");
        var snapshots = config.Snapshots.ToDictionary(pair => Identifier.Require(pair.Key), pair => CreateSnapshot(pair.Key, pair.Value), StringComparer.OrdinalIgnoreCase);
        var procedures = new Dictionary<string, ProjectProcedure>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, procedure) in config.Procedures)
        {
            var name = Identifier.Require(key);
            var dependencies = (procedure.DependsOn ?? []).Select(Identifier.Require).ToArray();
            if (dependencies.Distinct(StringComparer.OrdinalIgnoreCase).Count() != dependencies.Length || dependencies.Any(dependency => !names.Contains(dependency)))
                throw new BuildException($"Procedure '{name}' has duplicate or unknown model dependencies.");
            if (!procedures.TryAdd(name, new ProjectProcedure(name, new Relation(Identifier.Require(procedure.Schema ?? ""), Identifier.Require(procedure.Name ?? "")), dependencies)))
                throw new BuildException($"Duplicate procedure: {name}");
        }
        return new(config.Name, root, config.Profile, definitions, sources, sourceDefinitions, snapshots, ValidateHooks(config.OnRunStart), ValidateHooks(config.OnRunEnd), procedures);
    }
    public ValueTask<ProjectDefinition> LoadAsync(ProjectLoadRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var project = Load(request.ProjectRoot);
        cancellationToken.ThrowIfCancellationRequested();
        var nodes = project.Models
            .Select(model => new NodeId(project.Name, NodeKind.Model, model.Name))
            .ToImmutableArray();
        return ValueTask.FromResult(new ProjectDefinition(project.Name, nodes));
    }
    public static Profile LoadProfile(Project project, string? targetName = null, string? profilesDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(project);
        var profilesRoot = profilesDirectory is null ? project.Root : Path.GetFullPath(profilesDirectory);
        if (!Directory.Exists(profilesRoot) || new DirectoryInfo(profilesRoot).Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new BuildException("Missing or linked profiles directory.");
        var all = Yaml<Dictionary<string, ProfileGroup>>(Path.Combine(profilesRoot, "profiles.yml"));
        var targetKey = string.IsNullOrWhiteSpace(targetName) ? null : Identifier.Require(targetName);
        if (!all.TryGetValue(project.Profile, out var group) || !group.Outputs.TryGetValue(targetKey ?? group.Target, out var target))
            throw new BuildException("Profile or target not found.");
        if (string.IsNullOrWhiteSpace(target.Adapter) || target.TimeoutSeconds is < 1 or > 3600)
            throw new BuildException("Adapter name is required; timeouts must be 1–3600 seconds.");
        if (target.TrustCert && (target.Adapter != "sqlserver" || !target.LocalDevelopment))
            throw new BuildException("trust_cert requires local_development: true.");
        return new(target.Adapter, Identifier.Require(target.ConnectionStringEnv), target.TimeoutSeconds, target.LocalDevelopment, target.TrustCert, target.AllowStoreFailures, Identifier.Require(target.Schema));
    }

    private static DataTest CreateTest(TestConfig test)
    {
        var kind = test.Kind switch { "not_null" or "unique" or "accepted_values" or "relationships" or "singular" => test.Kind, _ => throw new BuildException("Unsupported data test.") };
        if (kind == "singular")
        {
            if (string.IsNullOrWhiteSpace(test.Sql)) throw new BuildException("Singular data tests require SQL.");
            return new(null, kind, ParseSeverity(test.Severity), StoreFailures: test.StoreFailures, Sql: test.Sql);
        }
        var column = Identifier.Require(test.Column);
        if (kind == "accepted_values" && (test.AcceptedValues is null || test.AcceptedValues.Count == 0)) throw new BuildException("accepted_values requires values.");
        if (kind == "relationships" && (string.IsNullOrWhiteSpace(test.RelatedModel) || string.IsNullOrWhiteSpace(test.RelatedColumn))) throw new BuildException("relationships requires related_model and related_column.");
        return new DataTest(column, kind, ParseSeverity(test.Severity), test.AcceptedValues, test.RelatedModel, test.RelatedColumn, test.StoreFailures);
    }

    private static IncrementalStrategy ParseStrategy(string? strategy) => strategy switch { null or "append" => IncrementalStrategy.Append, "upsert" => IncrementalStrategy.Upsert, "delete_insert" or "delete+insert" => IncrementalStrategy.DeleteInsert, _ => throw new BuildException("Unsupported incremental strategy.") };

    private static FreshnessPolicy? CreateFreshness(SourceFreshnessConfig? config)
    {
        if (config is null) return null;
        if (string.IsNullOrWhiteSpace(config.LoadedAt) || config.WarnAfterMinutes is null || config.ErrorAfterMinutes is null)
            throw new BuildException("Source freshness requires loaded_at, warn_after_minutes and error_after_minutes.");
        return new FreshnessPolicy(config.LoadedAt, TimeSpan.FromMinutes(config.WarnAfterMinutes.Value), TimeSpan.FromMinutes(config.ErrorAfterMinutes.Value), config.Timezone ?? "UTC");
    }

    private static SnapshotDefinition CreateSnapshot(string name, SnapshotConfig config)
    {
        var strategy = config.Strategy switch { "check" => SnapshotStrategy.Check, "timestamp" => SnapshotStrategy.Timestamp, _ => throw new BuildException("Snapshot strategy must be check or timestamp.") };
        var changeColumn = strategy == SnapshotStrategy.Check ? config.CheckColumn : config.UpdatedAt;
        var deletePolicy = config.DeletePolicy switch { null or "ignore" => SnapshotDeletePolicy.Ignore, "invalidate" => SnapshotDeletePolicy.Invalidate, "tombstone" => SnapshotDeletePolicy.Tombstone, _ => throw new BuildException("Unsupported snapshot delete policy.") };
        return new SnapshotDefinition(name, new Relation(Identifier.Require(config.Schema ?? "snapshots"), Identifier.Require(config.Table ?? name)), config.SourceSql ?? "", config.UniqueKey ?? "", changeColumn ?? "", strategy, deletePolicy, ValidateBuildDependencies(config.DependsOn));
    }

    private static TestSeverity ParseSeverity(string? severity) => severity switch { null or "error" => TestSeverity.Error, "warn" => TestSeverity.Warn, _ => throw new BuildException("Unsupported data test severity.") };
    private static string[] ValidateBuildDependencies(IEnumerable<string>? dependencies)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var dependency in dependencies ?? [])
        {
            if (!(dependency.StartsWith("seed:", StringComparison.OrdinalIgnoreCase) || dependency.StartsWith("snapshot:", StringComparison.OrdinalIgnoreCase)))
                throw new BuildException("Build dependencies must name a seed: or snapshot: resource.");
            var parts = dependency.Split(':', StringSplitOptions.None);
            if (parts.Length != 2 || string.IsNullOrWhiteSpace(parts[1])) throw new BuildException("Invalid build dependency.");
            result.Add($"{parts[0].ToLowerInvariant()}:{Identifier.Require(parts[1])}");
        }
        return result.OrderBy(static dependency => dependency, StringComparer.OrdinalIgnoreCase).ToArray();
    }
    private static string[] ValidateHooks(IEnumerable<string>? hooks) => (hooks ?? []).Select(hook => string.IsNullOrWhiteSpace(hook) ? throw new BuildException("Project hooks must be non-empty SQL strings.") : hook).ToArray();
}
public sealed class ProjectConfig
{
    public string Name { get; set; } = "";
    public int ConfigVersion { get; set; }
    public string Profile { get; set; } = "";
    public FolderConfig Defaults { get; set; } = new();
    public Dictionary<string, FolderConfig> Models { get; set; } = new();
    public Dictionary<string, FolderConfig> ModelOverrides { get; set; } = new();
    public Dictionary<string, SourceConfig> Sources { get; set; } = new();
    public Dictionary<string, List<TestConfig>> ModelTests { get; set; } = new();
    public Dictionary<string, SnapshotConfig> Snapshots { get; set; } = new();
    public List<string> OnRunStart { get; set; } = new();
    public List<string> OnRunEnd { get; set; } = new();
    public Dictionary<string, ProcedureConfig> Procedures { get; set; } = new();
    public Dictionary<string, ContractConfig> Contracts { get; set; } = new();
    public Dictionary<string, AccessConfig> Access { get; set; } = new();
    public Dictionary<string, ExposureConfig> Exposures { get; set; } = new();
    public Dictionary<string, MetricConfig> Metrics { get; set; } = new();
}
public sealed class ContractConfig { public bool Enforced { get; set; } = true; public string? Latest { get; set; } public List<ContractVersionConfig>? Versions { get; set; } }
public sealed class ContractVersionConfig { public string? Version { get; set; } public DateOnly? DeprecatedAfter { get; set; } public List<ContractColumnConfig>? Columns { get; set; } }
public sealed class ContractColumnConfig { public string? Name { get; set; } public string? DataType { get; set; } public bool Nullable { get; set; } }
public sealed class AccessConfig { public string? Level { get; set; } public string? Group { get; set; } }
public sealed class ExposureConfig { public string? Kind { get; set; } public string? OwnerName { get; set; } public string? OwnerEmail { get; set; } public string? Url { get; set; } public List<string>? DependsOn { get; set; } }
public sealed class MetricConfig { public string? Model { get; set; } public string? Measure { get; set; } }
public sealed record ProjectAdvancedDefinitions(IReadOnlyDictionary<string, VersionedModelDefinition> Contracts, IReadOnlyDictionary<string, GovernedModel> Access, IReadOnlyDictionary<string, ExposureDefinition> Exposures, IReadOnlyDictionary<string, MetricDefinition> Metrics);
public sealed class ProcedureConfig { public string? Schema { get; set; } public string? Name { get; set; } public List<string>? DependsOn { get; set; } }
public sealed class SnapshotConfig { public string? UniqueKey { get; set; } public string? Strategy { get; set; } public string? UpdatedAt { get; set; } public string? CheckColumn { get; set; } public string? DeletePolicy { get; set; } public string? Schema { get; set; } public string? Table { get; set; } public string? SourceSql { get; set; } public List<string>? DependsOn { get; set; } }
public sealed class FolderConfig { public string? Schema { get; set; } public string? Materialized { get; set; } public List<string>? UniqueKey { get; set; } public string? IncrementalStrategy { get; set; } public List<string>? DependsOn { get; set; } }
public sealed class SourceConfig
{
    public string Schema { get; set; } = "raw";
    public Dictionary<string,string> Tables { get; set; } = new();
    public Dictionary<string, SourceFreshnessConfig> Freshness { get; set; } = new();
    public Dictionary<string, List<string>> Columns { get; set; } = new();
    public Dictionary<string, string> Owners { get; set; } = new();
    public List<string> Hooks { get; set; } = new();
}
public sealed class SourceFreshnessConfig
{
    public string? LoadedAt { get; set; }
    public int? WarnAfterMinutes { get; set; }
    public int? ErrorAfterMinutes { get; set; }
    public string? Timezone { get; set; }
}
public sealed class TestConfig { public string Column { get; set; } = ""; public string Kind { get; set; } = ""; public string? Severity { get; set; } public List<string>? AcceptedValues { get; set; } public string? RelatedModel { get; set; } public string? RelatedColumn { get; set; } public bool StoreFailures { get; set; } public string? Sql { get; set; } }
public sealed class ProfileGroup { public string Target { get; set; } = "dev"; public Dictionary<string, TargetConfig> Outputs { get; set; } = new(); }
public sealed class TargetConfig
{
    public string Adapter { get; set; } = "sqlserver";
    public string ConnectionStringEnv { get; set; } = "DATABUILDRA_CONNECTION_STRING";
    public int TimeoutSeconds { get; set; } = 60;
    public bool LocalDevelopment { get; set; }
    public bool TrustCert { get; set; }
    public bool AllowStoreFailures { get; set; }
    public string Schema { get; set; } = "buildra_analytics";
}
