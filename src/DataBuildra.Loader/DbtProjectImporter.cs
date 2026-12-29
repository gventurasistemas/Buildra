using System.Collections.Immutable;
using System.Text.RegularExpressions;
using DataBuildra.Core;
using YamlDotNet.RepresentationModel;

namespace DataBuildra.Loader;

/// <summary>Reads the portable, declarative portion of a dbt project without modifying it or resolving credentials.</summary>
public static class DbtProjectImporter
{
    private const long MaximumYamlBytes = 1_048_576;

    public static DbtImportedProject Import(string directory, string? targetName = null, string? profilesDirectory = null)
    {
        var root = Path.GetFullPath(directory);
        if (!Directory.Exists(root) || new DirectoryInfo(root).Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new BuildException("Missing or linked dbt project directory.");

        var project = Mapping(ReadYaml(Path.Combine(root, "dbt_project.yml")), "dbt_project.yml");
        var name = RequiredScalar(project, "name", "dbt_project.yml");
        var profile = RequiredScalar(project, "profile", "dbt_project.yml");
        var configVersion = OptionalScalar(project, "config-version") ?? OptionalScalar(project, "config_version");
        if (configVersion is not null && configVersion != "2")
            throw new BuildException("Only dbt config-version: 2 is supported.");

        var selectedTarget = ImportTarget(root, profile, targetName, profilesDirectory);
        var propertyFiles = EnumeratePropertyFiles(root).ToImmutableArray();
        var properties = propertyFiles.Select(ReadYaml).Select(node => Mapping(node, "schema.yml")).ToArray();
        var sources = properties.SelectMany(ImportSources).ToImmutableArray();
        var models = properties.SelectMany(ImportModels).ToImmutableArray();
        var tests = sources.SelectMany(source => source.Tables).SelectMany(table => table.Tests)
            .Concat(models.SelectMany(model => model.Tests)).ToImmutableArray();
        var configurations = ImportConfigurations(project);
        var snapshots = ImportSnapshots(root, StringList(project, "snapshot-paths", "snapshots"));

        return new DbtImportedProject(
            root,
            name,
            profile,
            selectedTarget,
            StringList(project, "model-paths", "models"),
            StringList(project, "seed-paths", "seeds"),
            StringList(project, "macro-paths", "macros"),
            StringList(project, "snapshot-paths", "snapshots"),
            StringList(project, "test-paths", "tests"),
            ScalarMap(project, "vars"),
            StringList(project, "tags"),
            sources,
            models,
            tests,
            configurations,
            propertyFiles,
            snapshots);
    }

    private static ImmutableArray<DbtImportedSnapshot> ImportSnapshots(string root, ImmutableArray<string> paths)
    {
        var result = ImmutableArray.CreateBuilder<DbtImportedSnapshot>();
        foreach (var relative in paths)
        {
            var directory = Path.GetFullPath(Path.Combine(root, relative));
            if (!directory.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !Directory.Exists(directory)) continue;
            foreach (var path in Directory.EnumerateFiles(directory, "*.sql", SearchOption.AllDirectories).OrderBy(path => path, StringComparer.Ordinal))
            {
                var text = File.ReadAllText(path);
                var match = Regex.Match(text, @"\{%\s*snapshot\s+(?<name>[A-Za-z_][A-Za-z0-9_]*)\s*%\}(?<body>.*?)\{%\s*endsnapshot\s*%\}", RegexOptions.Singleline | RegexOptions.IgnoreCase);
                if (!match.Success) throw new BuildException($"Invalid dbt snapshot file: {Path.GetFileName(path)}");
                var body = match.Groups["body"].Value;
                var config = Regex.Match(body, @"config\s*\((?<args>.*?)\)", RegexOptions.Singleline | RegexOptions.IgnoreCase);
                if (!config.Success) continue;
                var args = config.Groups["args"].Value;
                string Arg(string key, bool required = true)
                {
                    var found = Regex.Match(args, $"\\b{key}\\s*=\\s*['\\\"](?<value>[^'\\\"]+)['\\\"]", RegexOptions.IgnoreCase);
                    if (found.Success) return found.Groups["value"].Value;
                    if (key.Equals("target_schema", StringComparison.OrdinalIgnoreCase) && Regex.IsMatch(args, @"\btarget_schema\s*=\s*target\.schema\b", RegexOptions.IgnoreCase)) return "";
                    if (required) throw new BuildException($"dbt snapshot '{match.Groups["name"].Value}' requires '{key}'.");
                    return "";
                }
                var sql = Regex.Replace(body, @"\{\{\s*config\s*\((?<args>.*?)\)\s*\}\}", "", RegexOptions.Singleline | RegexOptions.IgnoreCase).Trim();
                result.Add(new DbtImportedSnapshot(match.Groups["name"].Value, sql, Arg("unique_key"), Arg("strategy"), Arg("updated_at", false) is { Length: > 0 } updated ? updated : "updated_at", Arg("target_schema", false)));
            }
        }
        return result.ToImmutable();
    }

    private static DbtImportedTarget ImportTarget(string root, string profile, string? requestedTarget, string? profilesDirectory)
    {
        var profilesRoot = profilesDirectory is null ? root : Path.GetFullPath(profilesDirectory);
        if (!Directory.Exists(profilesRoot) || new DirectoryInfo(profilesRoot).Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new BuildException("Profiles directory is missing or linked.");
        var profilesPath = Path.Combine(profilesRoot, "profiles.yml");
        var profiles = Mapping(ReadYaml(profilesPath), "profiles.yml");
        if (!profiles.TryGetValue(profile, out var profileNode))
            throw new BuildException($"dbt profile '{profile}' was not found.");
        var group = Mapping(profileNode, "profiles.yml");
        var name = requestedTarget ?? OptionalScalar(group, "target") ?? throw new BuildException("dbt profile has no target.");
        var outputs = Mapping(RequiredNode(group, "outputs", "profiles.yml"), "profiles.yml");
        if (!outputs.TryGetValue(name, out var output))
            throw new BuildException($"dbt target '{name}' was not found.");
        var config = Mapping(output, "profiles.yml");
        var type = RequiredScalar(config, "type", "profiles.yml");
        return new DbtImportedTarget(name, type, OptionalScalar(config, "schema"), OptionalScalar(config, "database"), OptionalScalar(config, "path"), ScalarMap(config));
    }

    private static IEnumerable<DbtImportedSource> ImportSources(Dictionary<string, YamlNode> document)
    {
        if (!document.TryGetValue("sources", out var sourcesNode)) yield break;
        foreach (var sourceNode in Sequence(sourcesNode, "schema.yml"))
        {
            var source = Mapping(sourceNode, "schema.yml");
            var sourceName = RequiredScalar(source, "name", "schema.yml");
            var tables = source.TryGetValue("tables", out var tablesNode)
                ? Sequence(tablesNode, "schema.yml").Select(tableNode =>
                {
                    var table = Mapping(tableNode, "schema.yml");
                    var tests = Tests(table).Concat(Columns(table).SelectMany(column => column.Tests)).ToImmutableArray();
                    return new DbtImportedSourceTable(RequiredScalar(table, "name", "schema.yml"), tests);
                }).ToImmutableArray()
                : [];
            yield return new DbtImportedSource(sourceName, OptionalScalar(source, "schema"), StringList(source, "tags"), tables);
        }
    }

    private static IEnumerable<DbtImportedModel> ImportModels(Dictionary<string, YamlNode> document)
    {
        if (!document.TryGetValue("models", out var modelsNode)) yield break;
        foreach (var modelNode in Sequence(modelsNode, "schema.yml"))
        {
            var model = Mapping(modelNode, "schema.yml");
            var tests = Tests(model).Concat(Columns(model).SelectMany(column => column.Tests)).ToImmutableArray();
            yield return new DbtImportedModel(RequiredScalar(model, "name", "schema.yml"), StringList(model, "tags"), tests, Columns(model).ToImmutableArray());
        }
    }

    private static ImmutableArray<DbtImportedResourceConfig> ImportConfigurations(Dictionary<string, YamlNode> project)
    {
        var result = ImmutableArray.CreateBuilder<DbtImportedResourceConfig>();
        foreach (var resourceType in new[] { "models", "seeds", "snapshots" })
            if (project.TryGetValue(resourceType, out var section))
                FlattenConfigurations(resourceType, Mapping(section, "dbt_project.yml"), result);
        return result.ToImmutable();
    }

    private static void FlattenConfigurations(string path, Dictionary<string, YamlNode> section, ImmutableArray<DbtImportedResourceConfig>.Builder result)
    {
        var settings = section.Where(pair => pair.Key.StartsWith('+')).ToDictionary(pair => pair.Key[1..], pair => ConfigValue(pair.Value), StringComparer.Ordinal);
        if (settings.Count != 0) result.Add(new DbtImportedResourceConfig(path, settings.ToImmutableDictionary(StringComparer.Ordinal)));
        foreach (var child in section.Where(pair => !pair.Key.StartsWith('+')))
            if (child.Value is YamlMappingNode)
                FlattenConfigurations(path + "/" + child.Key, Mapping(child.Value, "dbt_project.yml"), result);
    }

    private static string ConfigValue(YamlNode node) => node switch
    {
        YamlScalarNode scalar when scalar.Value is not null => scalar.Value,
        YamlSequenceNode sequence => string.Join(",", sequence.Children.Select(item => item is YamlScalarNode scalar && scalar.Value is not null ? scalar.Value : throw new BuildException("Unsupported structured dbt project configuration."))),
        _ => throw new BuildException("Unsupported structured dbt project configuration.")
    };

    private static IEnumerable<DbtImportedColumn> Columns(Dictionary<string, YamlNode> owner)
    {
        if (!owner.TryGetValue("columns", out var columnsNode)) yield break;
        foreach (var columnNode in Sequence(columnsNode, "schema.yml"))
        {
            var column = Mapping(columnNode, "schema.yml");
            yield return new DbtImportedColumn(RequiredScalar(column, "name", "schema.yml"), Tests(column));
        }
    }

    private static ImmutableArray<DbtImportedTest> Tests(Dictionary<string, YamlNode> owner)
    {
        var key = owner.ContainsKey("data_tests") ? "data_tests" : "tests";
        if (!owner.TryGetValue(key, out var testsNode)) return [];
        return Sequence(testsNode, "schema.yml").Select(test => test switch
        {
            YamlScalarNode scalar when !string.IsNullOrWhiteSpace(scalar.Value) => new DbtImportedTest(scalar.Value!, ImmutableDictionary<string, string>.Empty),
            YamlMappingNode mapping when mapping.Children.Count == 1 => TestMapping(mapping),
            _ => throw new BuildException("Unsupported dbt test declaration in schema.yml.")
        }).ToImmutableArray();
    }

    private static DbtImportedTest TestMapping(YamlMappingNode mapping)
    {
        var pair = mapping.Children.Single();
        var name = (pair.Key as YamlScalarNode)?.Value;
        if (string.IsNullOrWhiteSpace(name)) throw new BuildException("Invalid dbt test name in schema.yml.");
        return new DbtImportedTest(name, pair.Value is YamlMappingNode values ? ScalarMap(Mapping(values, "schema.yml"), allowSequences: true) : ImmutableDictionary<string, string>.Empty);
    }

    private static IEnumerable<string> EnumeratePropertyFiles(string root) => Directory.EnumerateFiles(root, "*.yml", new EnumerationOptions
    {
        RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint, MaxRecursionDepth = 32, IgnoreInaccessible = false
    }).Where(path => !Path.GetFileName(path).Equals("dbt_project.yml", StringComparison.OrdinalIgnoreCase)
                    && !Path.GetFileName(path).Equals("profiles.yml", StringComparison.OrdinalIgnoreCase)
                    && !IsUnderTarget(root, path))
      .OrderBy(path => path, StringComparer.Ordinal);

    private static bool IsUnderTarget(string root, string path) => Path.GetRelativePath(root, path).Replace('\\', '/').StartsWith("target/", StringComparison.OrdinalIgnoreCase);
    private static YamlNode ReadYaml(string path)
    {
        var file = new FileInfo(path);
        if (!file.Exists || file.Length > MaximumYamlBytes || file.Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new BuildException($"Missing, linked or oversized file: {Path.GetFileName(path)}");
        try
        {
            var stream = new YamlStream();
            using var reader = file.OpenText();
            stream.Load(reader);
            if (stream.Documents.Count != 1 || stream.Documents[0].RootNode is null) throw new BuildException($"Invalid YAML: {Path.GetFileName(path)}");
            return stream.Documents[0].RootNode;
        }
        catch (YamlDotNet.Core.YamlException) { throw new BuildException($"Invalid YAML: {Path.GetFileName(path)}"); }
    }
    private static Dictionary<string, YamlNode> Mapping(YamlNode node, string file)
    {
        if (node is not YamlMappingNode mapping) throw new BuildException($"Expected YAML mapping in {file}.");
        var result = new Dictionary<string, YamlNode>(StringComparer.Ordinal);
        foreach (var pair in mapping.Children)
        {
            var key = (pair.Key as YamlScalarNode)?.Value;
            if (string.IsNullOrWhiteSpace(key) || !result.TryAdd(key, pair.Value)) throw new BuildException($"Invalid YAML: {file}");
        }
        return result;
    }
    private static IEnumerable<YamlNode> Sequence(YamlNode node, string file) => node is YamlSequenceNode sequence ? sequence.Children : throw new BuildException($"Expected YAML sequence in {file}.");
    private static YamlNode RequiredNode(Dictionary<string, YamlNode> map, string key, string file) => map.TryGetValue(key, out var node) ? node : throw new BuildException($"Missing '{key}' in {file}.");
    private static string RequiredScalar(Dictionary<string, YamlNode> map, string key, string file) => OptionalScalar(map, key) ?? throw new BuildException($"Missing '{key}' in {file}.");
    private static string? OptionalScalar(Dictionary<string, YamlNode> map, string key) => map.TryGetValue(key, out var node) && node is YamlScalarNode scalar ? scalar.Value : null;
    private static ImmutableArray<string> StringList(Dictionary<string, YamlNode> map, string key, string fallback = "")
    {
        if (!map.TryGetValue(key, out var node) && !string.IsNullOrEmpty(fallback)) map.TryGetValue(fallback, out node);
        return node switch
        {
            null => [],
            YamlScalarNode scalar when !string.IsNullOrWhiteSpace(scalar.Value) => [scalar.Value],
            YamlSequenceNode sequence => sequence.Children.Select(item => item as YamlScalarNode).Select(item => item?.Value).Select(value => value ?? throw new BuildException("Expected scalar YAML list item.")).ToImmutableArray(),
            _ => throw new BuildException($"Expected YAML string list for '{key}'.")
        };
    }
    private static ImmutableDictionary<string, string> ScalarMap(Dictionary<string, YamlNode> map, string key) => map.TryGetValue(key, out var node) ? ScalarMap(Mapping(node, "YAML")) : ImmutableDictionary<string, string>.Empty;
    private static ImmutableDictionary<string, string> ScalarMap(Dictionary<string, YamlNode> map, bool allowSequences = false) => map.ToImmutableDictionary(pair => pair.Key, pair => pair.Value switch
    {
        YamlScalarNode scalar when scalar.Value is not null => scalar.Value,
        YamlSequenceNode sequence when allowSequences => string.Join(",", sequence.Children.Select(item => item is YamlScalarNode scalar && scalar.Value is not null ? scalar.Value : throw new BuildException("Only scalar dbt vars and test arguments are supported."))),
        _ => throw new BuildException("Only scalar dbt vars and test arguments are supported.")
    }, StringComparer.Ordinal);
}

public sealed record DbtImportedProject(string Root, string Name, string Profile, DbtImportedTarget Target, ImmutableArray<string> ModelPaths, ImmutableArray<string> SeedPaths, ImmutableArray<string> MacroPaths, ImmutableArray<string> SnapshotPaths, ImmutableArray<string> TestPaths, ImmutableDictionary<string, string> Vars, ImmutableArray<string> Tags, ImmutableArray<DbtImportedSource> Sources, ImmutableArray<DbtImportedModel> Models, ImmutableArray<DbtImportedTest> Tests, ImmutableArray<DbtImportedResourceConfig> Configurations, ImmutableArray<string> PropertyFiles, ImmutableArray<DbtImportedSnapshot> Snapshots);
public sealed record DbtImportedTarget(string Name, string Type, string? Schema, string? Database, string? Path, ImmutableDictionary<string, string> Settings);
public sealed record DbtImportedSource(string Name, string? Schema, ImmutableArray<string> Tags, ImmutableArray<DbtImportedSourceTable> Tables);
public sealed record DbtImportedSourceTable(string Name, ImmutableArray<DbtImportedTest> Tests);
public sealed record DbtImportedModel(string Name, ImmutableArray<string> Tags, ImmutableArray<DbtImportedTest> Tests, ImmutableArray<DbtImportedColumn> Columns);
public sealed record DbtImportedColumn(string Name, ImmutableArray<DbtImportedTest> Tests);
public sealed record DbtImportedTest(string Name, ImmutableDictionary<string, string> Arguments);
public sealed record DbtImportedResourceConfig(string Path, ImmutableDictionary<string, string> Settings);
public sealed record DbtImportedSnapshot(string Name, string SourceSql, string UniqueKey, string Strategy, string ChangeColumn, string? TargetSchema);
