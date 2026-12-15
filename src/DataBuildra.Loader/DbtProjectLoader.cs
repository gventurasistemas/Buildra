using System.Collections.Immutable;
using DataBuildra.Core;
using DataBuildra.Jinja.Dbt;

namespace DataBuildra.Loader;

/// <summary>Converts the deliberately supported declarative dbt subset to native runtime contracts without writing the source project.</summary>
public sealed record DbtLoadedProject(Project Project, Profile Profile, string ConnectionString, DbtJinjaCompilationOptions Compilation);

public static class DbtProjectLoader
{
    public static DbtLoadedProject Load(string directory, string? targetName = null, IReadOnlySet<string>? allowedEnvironmentVariables = null)
    {
        var imported = DbtProjectImporter.Import(directory, targetName);
        if (!string.Equals(imported.Target.Type, "duckdb", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(imported.Target.Path))
            throw new BuildException("Only dbt DuckDB outputs with a local path are executable by DataBuildra.");

        var schema = Identifier.Require(imported.Target.Schema ?? "main");
        var sourceRelations = imported.Sources.SelectMany(source => source.Tables.Select(table =>
            new KeyValuePair<string, Relation>($"{Identifier.Require(source.Name)}.{Identifier.Require(table.Name)}", new Relation(Identifier.Require(source.Schema ?? schema), Identifier.Require(table.Name)))))
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);
        var modelMetadata = imported.Models.ToDictionary(model => model.Name, StringComparer.OrdinalIgnoreCase);
        var modelEntries = EnumerateSql(imported).Select(path => CreateModel(imported, schema, modelMetadata, path)).ToArray();
        var models = modelEntries.Select(entry => entry.Model).ToArray();
        if (models.Length == 0) throw new BuildException("No SQL models found in supported dbt model paths.");
        var project = new Project(Identifier.Require(imported.Name), imported.Root, Identifier.Require(imported.Profile), models, sourceRelations);
        var databasePath = Path.GetFullPath(Path.Combine(imported.Root, imported.Target.Path));
        if (!databasePath.StartsWith(imported.Root, StringComparison.OrdinalIgnoreCase)) throw new BuildException("dbt DuckDB path escapes the project directory.");
        var macros = LoadMacros(imported);
        var compilation = new DbtJinjaCompilationOptions(imported.Vars, allowedEnvironmentVariables, macros: macros,
            modelConfigurationLayers: modelEntries.ToDictionary(entry => entry.Model.Name, entry => (IReadOnlyList<DbtJinjaConfigLayer>)entry.Layers, StringComparer.OrdinalIgnoreCase));
        return new DbtLoadedProject(project, new Profile("duckdb", "", 60, Schema: schema), $"Data Source={databasePath}", compilation);
    }

    private static DbtMacroRegistry LoadMacros(DbtImportedProject imported)
    {
        var templates = new List<DbtMacroTemplate>();
        foreach (var macroPath in imported.MacroPaths)
            templates.AddRange(ReadMacroDirectory(imported.Root, macroPath, "project"));
        foreach (var package in PackageResolver.Resolve(imported.Root).Packages)
            templates.AddRange(ReadMacroDirectory(imported.Root, package.RelativePath, package.Namespace));
        return new DbtMacroRegistry(templates);
    }

    private static IEnumerable<DbtMacroTemplate> ReadMacroDirectory(string projectRoot, string relativePath, string package)
    {
        if (Path.IsPathRooted(relativePath)) throw new BuildException("Macro paths must be relative to the project.");
        var root = Path.GetFullPath(Path.Combine(projectRoot, relativePath));
        var boundary = projectRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!root.StartsWith(boundary, StringComparison.OrdinalIgnoreCase) || !Directory.Exists(root) || new DirectoryInfo(root).Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new BuildException("Macro path escapes the project or is unavailable.");
        foreach (var path in Directory.EnumerateFiles(root, "*.sql", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint, MaxRecursionDepth = 32 }).OrderBy(static path => path, StringComparer.Ordinal))
        {
            var file = new FileInfo(path);
            if (file.Length > 1_048_576 || file.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new BuildException("Macro file is linked or oversized.");
            yield return new DbtMacroTemplate(package, Identifier.Require(Path.GetFileNameWithoutExtension(path)), File.ReadAllText(path));
        }
    }

    private static IEnumerable<string> EnumerateSql(DbtImportedProject imported)
    {
        foreach (var relative in imported.ModelPaths)
        {
            var root = Path.GetFullPath(Path.Combine(imported.Root, relative));
            if (!root.StartsWith(imported.Root, StringComparison.OrdinalIgnoreCase) || !Directory.Exists(root)) continue;
            foreach (var path in Directory.EnumerateFiles(root, "*.sql", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint, MaxRecursionDepth = 32 }).OrderBy(path => path, StringComparer.Ordinal))
                yield return path;
        }
    }

    private static (Model Model, IReadOnlyList<DbtJinjaConfigLayer> Layers) CreateModel(DbtImportedProject imported, string schema, Dictionary<string, DbtImportedModel> metadata, string path)
    {
        var name = Identifier.Require(Path.GetFileNameWithoutExtension(path));
        metadata.TryGetValue(name, out var declaration);
        var tests = declaration is null ? [] : declaration.Columns.SelectMany(column => column.Tests.Select(test => ToTest(column.Name, test))).ToArray();
        var layers = ResolveConfigurationLayers(imported, path, declaration).ToArray();
        return (new Model(name, Path.GetRelativePath(imported.Root, path).Replace('\\', '/'), new Relation(schema, name), Materialization.View, File.ReadAllText(path), tests, Tags: declaration?.Tags.ToImmutableHashSet(StringComparer.OrdinalIgnoreCase)), layers);
    }

    private static IEnumerable<DbtJinjaConfigLayer> ResolveConfigurationLayers(DbtImportedProject imported, string path, DbtImportedModel? declaration)
    {
        var relative = Path.GetRelativePath(imported.Root, path).Replace('\\', '/');
        if (declaration is { Tags.Length: > 0 }) yield return new DbtJinjaConfigLayer(Tags: declaration.Tags.ToImmutableHashSet(StringComparer.OrdinalIgnoreCase));
        foreach (var config in imported.Configurations.Where(config => AppliesToModel(config.Path, relative, imported.Name)).OrderBy(config => NormalizedConfigPath(config.Path, imported.Name).Length))
            yield return ToLayer(config);
    }

    private static bool AppliesToModel(string path, string relative, string projectName)
    {
        var normalized = NormalizedConfigPath(path, projectName);
        var resourcePath = relative.EndsWith(".sql", StringComparison.OrdinalIgnoreCase) ? relative[..^4] : relative;
        return resourcePath.Equals(normalized, StringComparison.OrdinalIgnoreCase) || resourcePath.StartsWith(normalized + "/", StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizedConfigPath(string path, string projectName)
    {
        var prefix = "models/" + projectName;
        return path.Equals(prefix, StringComparison.OrdinalIgnoreCase) ? "models" : path.StartsWith(prefix + "/", StringComparison.OrdinalIgnoreCase) ? "models" + path[prefix.Length..] : path;
    }

    private static DbtJinjaConfigLayer ToLayer(DbtImportedResourceConfig config)
    {
        if (config.Settings.TryGetValue("database", out var database) && !string.IsNullOrWhiteSpace(database)) throw new BuildException("dbt database/catalog model configuration is not supported by the native relation contract.");
        return new DbtJinjaConfigLayer(
            Materialization: config.Settings.TryGetValue("materialized", out var materialized) ? ParseMaterialization(materialized) : null,
            Schema: config.Settings.GetValueOrDefault("schema"),
            Alias: config.Settings.GetValueOrDefault("alias"),
            Tags: config.Settings.TryGetValue("tags", out var tags) ? tags.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToImmutableHashSet(StringComparer.OrdinalIgnoreCase) : null);
    }

    private static Materialization ParseMaterialization(string value) => value switch { "view" => Materialization.View, "table" => Materialization.Table, "ephemeral" => Materialization.Ephemeral, "incremental" => Materialization.Incremental, _ => throw new BuildException("Unsupported dbt materialization.") };

    private static DataTest ToTest(string column, DbtImportedTest test) => test.Name switch
    {
        "not_null" => new DataTest(Identifier.Require(column), "not_null"),
        "unique" => new DataTest(Identifier.Require(column), "unique"),
        _ => throw new BuildException($"Unsupported dbt test '{test.Name}'.")
    };
}
