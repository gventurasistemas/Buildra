using System.Collections.Immutable;
using System.Text.Json;
using DataBuildra.Core;

namespace DataBuildra.Artifacts;

public sealed record ImportedDbtManifest(string SchemaVersion, ImmutableDictionary<string, string> Relations);

public static class DbtArtifactImport
{
    public const string SupportedManifestSchema = "https://schemas.getdbt.com/dbt/manifest/v12.json";

    public static ImportedDbtManifest ReadManifest(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) throw new BuildException("dbt manifest content is required.");
        JsonDocument document;
        try { document = JsonDocument.Parse(json); }
        catch (JsonException) { throw new BuildException("dbt manifest is not valid JSON."); }
        using (document)
        {
        var root = document.RootElement;
        if (!root.TryGetProperty("metadata", out var metadata) || metadata.ValueKind != JsonValueKind.Object || !metadata.TryGetProperty("dbt_schema_version", out var version) || version.ValueKind != JsonValueKind.String)
            throw new BuildException("dbt manifest metadata.dbt_schema_version is required.");
        var schema = version.GetString();
        if (!string.Equals(schema, SupportedManifestSchema, StringComparison.Ordinal)) throw new BuildException("Unsupported dbt manifest schema version.");
        if (!root.TryGetProperty("nodes", out var nodes) || nodes.ValueKind != JsonValueKind.Object) throw new BuildException("dbt manifest nodes is required.");
        var relations = ImmutableDictionary.CreateBuilder<string, string>(StringComparer.Ordinal);
        foreach (var property in nodes.EnumerateObject())
        {
            var node = property.Value;
            if (node.ValueKind != JsonValueKind.Object || !node.TryGetProperty("unique_id", out var id) || id.ValueKind != JsonValueKind.String || !node.TryGetProperty("relation_name", out var relation) || relation.ValueKind != JsonValueKind.String)
                throw new BuildException("dbt manifest node requires unique_id and relation_name.");
            var key = id.GetString(); var value = relation.GetString();
            if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(value) || !relations.TryAdd(key, value)) throw new BuildException("dbt manifest has an invalid or duplicate relation.");
        }
        return new ImportedDbtManifest(schema!, relations.ToImmutable());
        }
    }

    public static IReadOnlyDictionary<string, Relation> ReadDeferredModelRelations(string json)
    {
        var manifest = ReadManifest(json);
        var result = new Dictionary<string, Relation>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in manifest.Relations)
        {
            var parts = pair.Key.Split('.', StringSplitOptions.None);
            if (parts.Length != 3 || !string.Equals(parts[0], "model", StringComparison.Ordinal) || string.IsNullOrWhiteSpace(parts[2])) continue;
            if (!result.TryAdd(Identifier.Require(parts[2]), ParseNativeRelation(pair.Value))) throw new BuildException($"dbt manifest has duplicate model relation: {parts[2]}.");
        }
        if (result.Count == 0) throw new BuildException("dbt manifest contains no supported model relations.");
        return result;
    }

    private static Relation ParseNativeRelation(string value)
    {
        var parts = value.Split('.', StringSplitOptions.None);
        if (parts.Length is not (2 or 3)) throw new BuildException("dbt relation must contain schema/name or database/schema/name.");
        return parts.Length == 2
            ? new Relation(ParseIdentifier(parts[0]), ParseIdentifier(parts[1]))
            : new Relation(ParseIdentifier(parts[1]), ParseIdentifier(parts[2]), ParseIdentifier(parts[0]));
    }

    private static string ParseIdentifier(string value)
    {
        var trimmed = value.Trim();
        if (trimmed.Length >= 2 && trimmed[0] == '"' && trimmed[^1] == '"') trimmed = trimmed[1..^1];
        return Identifier.Require(trimmed);
    }
}

public static class DbtArtifactExport
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    public static ArtifactDocument Manifest(Project project, IReadOnlyList<CompiledModel> plan)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(plan);
        var nodes = plan.ToDictionary(
            node => $"model.{project.Name}.{node.Model.Name}",
            node => (object)new
            {
                unique_id = $"model.{project.Name}.{node.Model.Name}",
                resource_type = "model",
                name = node.Model.Name,
                relation_name = node.Model.Relation.Database is null
                    ? $"\"{node.Model.Relation.Schema}\".\"{node.Model.Relation.Name}\""
                    : $"\"{node.Model.Relation.Database}\".\"{node.Model.Relation.Schema}\".\"{node.Model.Relation.Name}\"",
                depends_on = new { nodes = node.Dependencies.Select(parent => $"model.{project.Name}.{parent}").ToArray() }
            }, StringComparer.Ordinal);
        var document = new
        {
            metadata = new { dbt_schema_version = DbtArtifactImport.SupportedManifestSchema, generated_by = "DataBuildra" },
            nodes
        };
        return new ArtifactDocument("manifest.dbt.json", JsonSerializer.Serialize(document, Json));
    }
}
