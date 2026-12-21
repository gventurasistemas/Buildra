using System.Security.Cryptography;
using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using DataBuildra.Core;
using DataBuildra.Lineage;
using DataBuildra.Sdk;

namespace DataBuildra.Artifacts;

public static class ArtifactSchemas
{
    public const int Version = 1;
    public const string ManifestFileName = "manifest.json";
    public const string RunResultsFileName = "run_results.json";
    public const string LineageFileName = "lineage.json";
    public const string CatalogFileName = "catalog.json";
    public const string SourcesFileName = "sources.json";

    public static void Validate(string name, string json)
    {
        if (name is not (ManifestFileName or RunResultsFileName or LineageFileName or CatalogFileName or SourcesFileName)) return;
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        Require(root, "schema_version", JsonValueKind.Number);
        if (root.GetProperty("schema_version").GetInt32() != Version)
            throw new BuildException($"Unsupported artifact schema version in {name}.");

        if (name == ManifestFileName)
        {
            Require(root, "project_id", JsonValueKind.String);
            Require(root, "engine_version", JsonValueKind.String);
            Require(root, "nodes", JsonValueKind.Array);
            Require(root, "edges", JsonValueKind.Array);
            Require(root, "config", JsonValueKind.Object);
            Require(root, "hashes", JsonValueKind.Object);
            Require(root, "adapter", JsonValueKind.String);
            Require(root, "capabilities", JsonValueKind.Object);
        }
        else if (name == RunResultsFileName)
        {
            Require(root, "run_id", JsonValueKind.String);
            Require(root, "started_at_utc", JsonValueKind.String);
            Require(root, "completed_at_utc", JsonValueKind.String);
            Require(root, "status", JsonValueKind.String);
            Require(root, "elapsed_ms", JsonValueKind.Number);
            Require(root, "results", JsonValueKind.Array);
        }
        else if (name == LineageFileName)
        {
            Require(root, "nodes", JsonValueKind.Array);
            Require(root, "edges", JsonValueKind.Array);
            Require(root, "column_edges", JsonValueKind.Array);
            Require(root, "column_unknowns", JsonValueKind.Array);
        }
        else
        {
            Require(root, "sources", JsonValueKind.Array);
        }
    }

    private static void Require(JsonElement root, string property, JsonValueKind kind)
    {
        if (!root.TryGetProperty(property, out var value) || value.ValueKind != kind)
            throw new BuildException($"Artifact is missing required {property} ({kind}).");
    }
}

public static class ArtifactBuilder
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static ArtifactDocument Manifest(Project project, IReadOnlyList<CompiledModel> plan, string adapter = "sqlserver")
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(plan);
        var nodes = plan.Select(node => new
        {
            name = node.Model.Name,
            path = node.Model.Path.Replace('\\', '/'),
            relation = node.Model.Relation.Sql,
            materialization = node.Model.Materialization.ToString().ToLowerInvariant(),
            dependencies = node.Dependencies,
            sql_sha256 = Hash(node.Sql)
        }).ToArray();
        var edges = plan.SelectMany(node => node.Dependencies.Select(parent => new { from = parent, to = node.Model.Name })).ToArray();
        var hashes = plan.ToDictionary(node => node.Model.Name, node => Hash(node.Sql), StringComparer.Ordinal);
        var artifact = new
        {
            schema_version = ArtifactSchemas.Version,
            project_id = project.Name,
            engine_version = "0.1.0-alpha.1",
            nodes,
            edges,
            config = new { profile = project.Profile, connection_string = "[REDACTED]" },
            hashes,
            adapter,
            capabilities = new { transactions = true, cancellation = true, replace_view = true, table_promotion = true }
        };
        return new ArtifactDocument(ArtifactSchemas.ManifestFileName, JsonSerializer.Serialize(artifact, Json));
    }

    public static ArtifactDocument RunResults(string command, IReadOnlyList<NodeResult> results, DateTimeOffset? startedAtUtc = null, Guid? runId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(command);
        ArgumentNullException.ThrowIfNull(results);
        var started = (startedAtUtc ?? DateTimeOffset.UtcNow).ToUniversalTime();
        var completed = DateTimeOffset.UtcNow;
        var failed = results.Any(result => result.Status is NodeStatus.Failed or NodeStatus.Cancelled);
        var artifact = new
        {
            schema_version = ArtifactSchemas.Version,
            run_id = (runId ?? Guid.NewGuid()).ToString("D"),
            started_at_utc = started,
            completed_at_utc = completed,
            status = failed ? "error" : "success",
            elapsed_ms = Math.Max(0, (long)(completed - started).TotalMilliseconds),
            command,
            diagnostics = Array.Empty<object>(),
            results = results.Select(result => new { name = result.Name, status = result.Status.ToString().ToLowerInvariant(), quality = result.Quality.ToString().ToLowerInvariant(), elapsed_ms = result.DurationMs, error = result.Error, attempts = result.Attempts, affected_rows = (int?)null }).ToArray()
        };
        return new ArtifactDocument(ArtifactSchemas.RunResultsFileName, JsonSerializer.Serialize(artifact, Json));
    }

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();

    public static ArtifactDocument Lineage(Project project, IReadOnlyList<CompiledModel> plan, string adapter = "sqlserver")
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(plan);
        var nodes = plan.Select(node => new { name = node.Model.Name, relation = node.Model.Relation.Sql }).ToArray();
        var edges = plan.SelectMany(node => node.Dependencies.Select(parent => new { from = parent, to = node.Model.Name, confidence = "explicit" })).ToArray();
        var dialect = adapter.ToLowerInvariant() switch
        {
            "sqlserver" => SqlDialect.SqlServer,
            "postgres" or "postgresql" => SqlDialect.PostgreSql,
            "duckdb" => SqlDialect.DuckDb,
            _ => SqlDialect.SqlServer,
        };
        var catalog = new Dictionary<string, LineageRelationSchema>(StringComparer.OrdinalIgnoreCase);
        if (project.SourceDefinitions is not null)
        {
            foreach (var source in project.SourceDefinitions.Values.Where(source => source.Columns.Count > 0))
            {
                var relation = RelationKey(source.Relation);
                catalog[relation] = new LineageRelationSchema(relation, source.Columns);
            }
        }

        var columnEdges = new List<object>();
        var columnUnknowns = new List<object>();
        foreach (var node in plan)
        {
            var target = RelationKey(node.Model.Relation);
            var result = ColumnLineageAnalyzer.Analyze(target, node.Sql, dialect, catalog.Values);
            foreach (var finding in result.Columns)
            {
                if (finding.Confidence == LineageConfidence.Unknown)
                {
                    columnUnknowns.Add(new { relation = target, column = finding.TargetColumn, reason = finding.Reason });
                    continue;
                }
                foreach (var source in finding.Sources)
                {
                    columnEdges.Add(new
                    {
                        from_relation = source.Relation,
                        from_column = source.Column,
                        to_relation = target,
                        to_column = finding.TargetColumn,
                        confidence = finding.Confidence.ToString().ToLowerInvariant(),
                    });
                }
            }

            var outputColumns = result.Columns
                .Where(finding => finding.Confidence != LineageConfidence.Unknown && !finding.TargetColumn.StartsWith('<'))
                .Select(finding => finding.TargetColumn)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (outputColumns.Length > 0) catalog[target] = new LineageRelationSchema(target, outputColumns);
        }

        return new ArtifactDocument(ArtifactSchemas.LineageFileName, JsonSerializer.Serialize(new
        {
            schema_version = ArtifactSchemas.Version,
            nodes,
            edges,
            column_edges = columnEdges,
            column_unknowns = columnUnknowns,
        }, Json));
    }

    private static string RelationKey(Relation relation) => $"{relation.Schema}.{relation.Name}";

    public static ArtifactDocument Catalog(Project project) => new(ArtifactSchemas.CatalogFileName, JsonSerializer.Serialize(new
    { schema_version = ArtifactSchemas.Version, sources = project.SourceDefinitions?.Values.Select(source => new { source.Name, relation = source.Relation.Sql, source.Columns, source.Owner }) ?? [] }, Json));

    public static ArtifactDocument Sources(Project project) => new(ArtifactSchemas.SourcesFileName, JsonSerializer.Serialize(new
    { schema_version = ArtifactSchemas.Version, sources = project.SourceDefinitions?.Values.Select(source => new { source.Name, relation = source.Relation.Sql, source.Columns, source.Owner }) ?? [] }, Json));

    public static ArtifactDocument Freshness(Project project) => new("freshness.json", JsonSerializer.Serialize(new
    { schema_version = ArtifactSchemas.Version, sources = project.SourceDefinitions?.Values.Where(source => source.Freshness is not null).Select(source => new { source.Name, loaded_at = source.Freshness!.LoadedAtColumn, warn_after_minutes = source.Freshness.WarnAfter.TotalMinutes, error_after_minutes = source.Freshness.ErrorAfter.TotalMinutes }) ?? [] }, Json));

    public static ArtifactDocument Documentation(Project project, IReadOnlyList<CompiledModel> plan)
    {
        var models = string.Join("", plan.Select(node => $"<li>{System.Net.WebUtility.HtmlEncode(node.Model.Name)} — {System.Net.WebUtility.HtmlEncode(node.Model.Relation.Sql)}</li>"));
        var sources = string.Join("", project.SourceDefinitions?.Values.Select(source => $"<li>{System.Net.WebUtility.HtmlEncode(source.Name)} — {System.Net.WebUtility.HtmlEncode(source.Relation.Sql)}</li>") ?? []);
        return new ArtifactDocument("docs/index.html", $"<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"><title>DataBuildra documentation</title></head><body><h1>{System.Net.WebUtility.HtmlEncode(project.Name)}</h1><h2>Models</h2><ul>{models}</ul><h2>Sources</h2><ul>{sources}</ul></body></html>");
    }

    public static ArtifactDocument Governance(string json) => new("governance.json", json);
}

public sealed partial class AtomicFileArtifactStore(string root) : IArtifactStore
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> WriteLocks = new(StringComparer.OrdinalIgnoreCase);
    private readonly string _root = Path.GetFullPath(root ?? throw new ArgumentNullException(nameof(root)));

    public async ValueTask WriteAsync(ArtifactDocument artifact, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(artifact);
        var relativePath = ValidateRelativePath(artifact.Name);
        ArtifactSchemas.Validate(relativePath, artifact.Json);
        var content = RedactJson(artifact.Json);
        var destination = Path.Combine(_root, relativePath);
        var gate = WriteLocks.GetOrAdd(destination, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        try
        {
        var directory = Path.GetDirectoryName(destination) ?? throw new BuildException("Artifact directory is required.");
        Directory.CreateDirectory(directory);
        if (new DirectoryInfo(directory).Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new BuildException("Linked artifact directory rejected.");

        var temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllTextAsync(temporary, content, new UTF8Encoding(false), cancellationToken);
            File.Move(temporary, destination, true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
        }
        finally { gate.Release(); }
    }

    private static string ValidateRelativePath(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || Path.IsPathRooted(name)) throw new BuildException("Artifact path must be relative.");
        var normalized = name.Replace('\\', '/');
        if (normalized.Split('/').Any(static segment => segment is "" or "." or "..")) throw new BuildException("Artifact path is unsafe.");
        return normalized;
    }

    private static string RedactJson(string content)
    {
        try
        {
            var node = JsonNode.Parse(content);
            Redact(node, null);
            return node?.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) ?? content;
        }
        catch (JsonException)
        {
            return content;
        }
    }

    private static void Redact(JsonNode? node, string? propertyName)
    {
        if (node is JsonObject obj)
        {
            foreach (var item in obj.ToList())
            {
                if (SensitiveName().IsMatch(item.Key)) obj[item.Key] = "[REDACTED]";
                else Redact(item.Value, item.Key);
            }
        }
        else if (node is JsonArray array)
            foreach (var item in array) Redact(item, propertyName);
        else if (node is JsonValue value && propertyName is not null && SensitiveValue().IsMatch(value.ToJsonString()))
        {
            // A value resembling a connection string must not survive under a benign-looking key.
            value.ReplaceWith("[REDACTED]");
        }
    }

    [GeneratedRegex("(password|passwd|secret|token|connection[_-]?string|access[_-]?key)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SensitiveName();

    [GeneratedRegex("(password|passwd|secret|token)\\s*=", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SensitiveValue();
}
