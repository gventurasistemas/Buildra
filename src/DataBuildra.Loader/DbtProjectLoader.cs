using System.Collections.Immutable;
using DataBuildra.Core;
using DataBuildra.Jinja.Dbt;
using System.Text.RegularExpressions;

namespace DataBuildra.Loader;

/// <summary>Converts the deliberately supported declarative dbt subset to native runtime contracts without writing the source project.</summary>
public sealed record DbtLoadedProject(Project Project, Profile Profile, string ConnectionString, DbtJinjaCompilationOptions Compilation, string ConfigurationFingerprint = "");

public static class DbtProjectLoader
{
    public static DbtLoadedProject Load(string directory, string? targetName = null, IReadOnlySet<string>? allowedEnvironmentVariables = null)
    {
        var imported = DbtProjectImporter.Import(directory, targetName);
        var target = imported.Target;
        var adapter = target.Type.ToLowerInvariant() switch
        {
            "duckdb" when !string.IsNullOrWhiteSpace(target.Path) => "duckdb",
            "postgres" or "postgresql" => "postgres",
            "sqlserver" or "mssql" => "sqlserver",
            _ => throw new BuildException($"Unsupported dbt output type '{target.Type}'. Supported executable outputs are DuckDB, PostgreSQL and SQL Server.")
        };

        var schema = Identifier.Require(imported.Target.Schema ?? "main");
        var sourceRelations = imported.Sources.SelectMany(source => source.Tables.Select(table =>
            new KeyValuePair<string, Relation>($"{Identifier.Require(source.Name)}.{Identifier.Require(table.Name)}", new Relation(Identifier.Require(source.Schema ?? schema), Identifier.Require(table.Name)))))
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);
        var modelMetadata = imported.Models.ToDictionary(model => model.Name, StringComparer.OrdinalIgnoreCase);
        var modelEntries = EnumerateSql(imported).Select(path => CreateModel(imported, schema, modelMetadata, path)).ToArray();
        var models = modelEntries.Select(entry => entry.Model).ToArray();
        if (models.Length == 0) throw new BuildException("No SQL models found in supported dbt model paths.");
        var snapshots = imported.Snapshots.ToDictionary(snapshot => snapshot.Name, snapshot =>
        {
            var sourceSql = ResolveSnapshotRefs(snapshot.SourceSql, schema);
            var dependencies = ExtractSnapshotDependencies(snapshot.SourceSql);
            return new SnapshotDefinition(
                snapshot.Name,
                new Relation(Identifier.Require(string.IsNullOrWhiteSpace(snapshot.TargetSchema) ? schema : snapshot.TargetSchema), snapshot.Name),
                sourceSql,
                snapshot.UniqueKey,
                snapshot.ChangeColumn,
                snapshot.Strategy.Equals("timestamp", StringComparison.OrdinalIgnoreCase) ? SnapshotStrategy.Timestamp : SnapshotStrategy.Check,
                SnapshotDeletePolicy.Ignore,
                dependencies);
        }, StringComparer.OrdinalIgnoreCase);
        var project = new Project(Identifier.Require(imported.Name), imported.Root, Identifier.Require(imported.Profile), models, sourceRelations, SnapshotDefinitions: snapshots);
        var connection = adapter == "duckdb" ? BuildDuckDbConnection(imported.Root, target.Path!) : BuildServerConnection(target, adapter, allowedEnvironmentVariables);
        var macros = LoadMacros(imported);
        var compilation = new DbtJinjaCompilationOptions(imported.Vars, allowedEnvironmentVariables, macros: macros,
            modelConfigurationLayers: modelEntries.ToDictionary(entry => entry.Model.Name, entry => (IReadOnlyList<DbtJinjaConfigLayer>)entry.Layers, StringComparer.OrdinalIgnoreCase));
        var configFiles = Directory.EnumerateFiles(imported.Root, "*.yml", SearchOption.TopDirectoryOnly).OrderBy(path => path, StringComparer.OrdinalIgnoreCase);
        var configText = string.Join("\n", configFiles.Select(File.ReadAllText));
        var fingerprint = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(configText)));
        var trustCertificate = adapter == "sqlserver" && ParseBool(target.Settings.GetValueOrDefault("trust_server_certificate"));
        return new DbtLoadedProject(project, new Profile(adapter, "", 60, TrustCert: trustCertificate, Schema: schema), connection, compilation, fingerprint);
    }

    private static string ResolveSnapshotRefs(string sql, string schema) =>
        Regex.Replace(sql, "\\{\\{\\s*ref\\(['\\\"](?<name>[A-Za-z_][A-Za-z0-9_]*)['\\\"]\\)\\s*\\}\\}", match =>
            $"{Identifier.Require(schema)}.{Identifier.Require(match.Groups["name"].Value)}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static string[] ExtractSnapshotDependencies(string sql) =>
        Regex.Matches(sql, "\\{\\{\\s*ref\\(['\\\"](?<name>[A-Za-z_][A-Za-z0-9_]*)['\\\"]\\)\\s*\\}\\}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)
            .Cast<Match>()
            .Select(match => $"test:{Identifier.Require(match.Groups["name"].Value)}")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

    private static string BuildDuckDbConnection(string root, string relativePath)
    {
        var databasePath = Path.GetFullPath(Path.Combine(root, relativePath));
        var boundary = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!databasePath.StartsWith(boundary, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)) throw new BuildException("dbt DuckDB path escapes the project directory.");
        return $"Data Source={databasePath}";
    }

    private static string BuildServerConnection(DbtImportedTarget target, string adapter, IReadOnlySet<string>? allowedEnvironmentVariables)
    {
        var values = target.Settings.ToDictionary(pair => pair.Key, pair => Resolve(pair.Value, allowedEnvironmentVariables), StringComparer.OrdinalIgnoreCase);
        if (values.TryGetValue("connection_string", out var raw) || values.TryGetValue("connection", out raw)) return raw;
        var host = Required(values, adapter == "postgres" ? "host" : "server", adapter);
        var database = Required(values, adapter == "postgres" ? "dbname" : "database", adapter);
        var user = values.GetValueOrDefault("user") ?? values.GetValueOrDefault("username");
        var password = values.GetValueOrDefault("password");
        var integrated = adapter == "sqlserver" && (ParseBool(values.GetValueOrDefault("windows_login")) || ParseBool(values.GetValueOrDefault("trusted_connection")));
        if (!integrated && (string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(password))) throw new BuildException($"dbt {adapter} output requires user and password or connection_string.");
        var port = values.GetValueOrDefault("port");
        if (adapter == "postgres")
            return $"Host={host};Port={port ?? "5432"};Database={database};Username={user};Password={password};Search Path={Identifier.Require(target.Schema ?? "public")}";
        var server = string.IsNullOrWhiteSpace(port) ? host : $"{host},{port}";
        var encrypt = values.GetValueOrDefault("encrypt") ?? "True";
        var trust = values.GetValueOrDefault("trust_server_certificate") ?? "False";
        return integrated
            ? $"Server={server};Database={database};Integrated Security=True;Encrypt={encrypt};TrustServerCertificate={trust}"
            : $"Server={server};Database={database};User ID={user};Password={password};Encrypt={encrypt};TrustServerCertificate={trust}";
    }

    private static string Required(Dictionary<string, string> values, string key, string adapter) => values.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : throw new BuildException($"dbt {adapter} output requires '{key}'.");
    private static bool ParseBool(string? value) => value is not null && (value.Equals("true", StringComparison.OrdinalIgnoreCase) || value.Equals("1", StringComparison.OrdinalIgnoreCase));
    private static string Resolve(string value, IReadOnlySet<string>? allowed)
    {
        var match = Regex.Match(value, "^\\{\\{\\s*env_var\\(['\"]([^'\"]+)['\"](?:\\s*,\\s*['\"]([^'\"]*)['\"])?\\)\\s*\\}\\}$");
        if (!match.Success) return value;
        var name = match.Groups[1].Value;
        if (allowed is not null && !allowed.Contains(name)) throw new BuildException($"Environment variable '{name}' is not allowed.");
        return Environment.GetEnvironmentVariable(name) ?? (match.Groups[2].Success ? match.Groups[2].Value : throw new BuildException($"Environment variable '{name}' is not set."));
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
        "accepted_values" when test.Arguments.TryGetValue("values", out var values) => new DataTest(Identifier.Require(column), "accepted_values", AcceptedValues: values.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)),
        _ => throw new BuildException($"Unsupported dbt test '{test.Name}'.")
    };
}
