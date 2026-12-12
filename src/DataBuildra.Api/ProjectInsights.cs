using System.Collections.Concurrent;
using System.Text.Json;
using DataBuildra.Artifacts;
using Dapper;
using Npgsql;

namespace DataBuildra.Api;

public sealed record ArtifactImportRequest(string? ManifestJson, string? LineageJson, string? FreshnessJson, string? RunResultsJson);
public sealed record GraphNodeResponse(string Id, string Name, string Type, string? Relation = null);
public sealed record GraphEdgeResponse(string From, string To, string Confidence);
public sealed record FreshnessResponse(string Name, string LoadedAt, double WarnAfterMinutes, double ErrorAfterMinutes);
public sealed record TestResultResponse(string Name, string Status, string Quality, long ElapsedMs);
public sealed record ProjectInsights(IReadOnlyList<GraphNodeResponse> Nodes, IReadOnlyList<GraphEdgeResponse> Edges, IReadOnlyList<FreshnessResponse> Freshness, IReadOnlyList<TestResultResponse> Tests);

public interface IProjectInsightsStore
{
    Task<ProjectInsights?> GetAsync(Guid projectId, CancellationToken cancellationToken);
    Task ImportAsync(Guid projectId, ArtifactImportRequest request, CancellationToken cancellationToken);
}

public sealed class InMemoryProjectInsightsStore : IProjectInsightsStore
{
    private const int MaxArtifactLength = 1_000_000;
    private readonly ConcurrentDictionary<Guid, ProjectInsights> _items = new();
    public Task<ProjectInsights?> GetAsync(Guid projectId, CancellationToken cancellationToken) { cancellationToken.ThrowIfCancellationRequested(); return Task.FromResult(_items.TryGetValue(projectId, out var item) ? item : null); }
    public Task ImportAsync(Guid projectId, ArtifactImportRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ValidateLength(request.ManifestJson); ValidateLength(request.LineageJson); ValidateLength(request.FreshnessJson); ValidateLength(request.RunResultsJson);
        _items[projectId] = ArtifactInsightParser.Parse(request);
        return Task.CompletedTask;
    }
    private static void ValidateLength(string? json) { if (json is { Length: > MaxArtifactLength }) throw new ArgumentOutOfRangeException(nameof(json), "Artifact exceeds the 1 MB limit."); }
}

public sealed class PostgresProjectInsightsStore : IProjectInsightsStore
{
    private readonly string _connectionString;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public PostgresProjectInsightsStore(string connectionString) => _connectionString = connectionString;
    public async Task<ProjectInsights?> GetAsync(Guid projectId, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<Row>(new CommandDefinition("SELECT nodes::text AS Nodes, edges::text AS Edges, freshness::text AS Freshness, tests::text AS Tests FROM databuildra_project_insights WHERE project_id=@projectId;", new { projectId }, cancellationToken: cancellationToken));
        return row is null ? null : new(Deserialize<GraphNodeResponse>(row.Nodes), Deserialize<GraphEdgeResponse>(row.Edges), Deserialize<FreshnessResponse>(row.Freshness), Deserialize<TestResultResponse>(row.Tests));
    }
    public async Task ImportAsync(Guid projectId, ArtifactImportRequest request, CancellationToken cancellationToken)
    {
        var item = ArtifactInsightParser.Parse(request);
        await using var connection = await OpenAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition("INSERT INTO databuildra_project_insights (project_id, nodes, edges, freshness, tests, updated_at_utc) VALUES (@ProjectId, CAST(@Nodes AS jsonb), CAST(@Edges AS jsonb), CAST(@Freshness AS jsonb), CAST(@Tests AS jsonb), CURRENT_TIMESTAMP) ON CONFLICT (project_id) DO UPDATE SET nodes=EXCLUDED.nodes, edges=EXCLUDED.edges, freshness=EXCLUDED.freshness, tests=EXCLUDED.tests, updated_at_utc=EXCLUDED.updated_at_utc;", new { ProjectId = projectId, Nodes = JsonSerializer.Serialize(item.Nodes, Json), Edges = JsonSerializer.Serialize(item.Edges, Json), Freshness = JsonSerializer.Serialize(item.Freshness, Json), Tests = JsonSerializer.Serialize(item.Tests, Json) }, cancellationToken: cancellationToken));
    }
    private static T[] Deserialize<T>(string json) => JsonSerializer.Deserialize<T[]>(json, Json) ?? [];
    private async Task<NpgsqlConnection> OpenAsync(CancellationToken cancellationToken) { var connection = new NpgsqlConnection(_connectionString); await connection.OpenAsync(cancellationToken); return connection; }
    private sealed record Row(string Nodes, string Edges, string Freshness, string Tests);
}

public static class ArtifactInsightParser
{
    public static ProjectInsights Parse(ArtifactImportRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.ManifestJson) && string.IsNullOrWhiteSpace(request.LineageJson) && string.IsNullOrWhiteSpace(request.FreshnessJson) && string.IsNullOrWhiteSpace(request.RunResultsJson)) throw new ArgumentException("At least one artifact is required.", nameof(request));
        if (!string.IsNullOrWhiteSpace(request.ManifestJson)) ArtifactSchemas.Validate(ArtifactSchemas.ManifestFileName, request.ManifestJson);
        if (!string.IsNullOrWhiteSpace(request.RunResultsJson)) ArtifactSchemas.Validate(ArtifactSchemas.RunResultsFileName, request.RunResultsJson);
        var (nodes, edges) = ParseGraph(request.LineageJson, request.ManifestJson);
        return new ProjectInsights(nodes, edges, ParseFreshness(request.FreshnessJson), ParseTests(request.RunResultsJson));
    }
    private static (IReadOnlyList<GraphNodeResponse>, IReadOnlyList<GraphEdgeResponse>) ParseGraph(string? lineageJson, string? manifestJson)
    {
        var json = string.IsNullOrWhiteSpace(lineageJson) ? manifestJson : lineageJson;
        if (string.IsNullOrWhiteSpace(json)) return ([], []);
        using var document = JsonDocument.Parse(json); var root = document.RootElement;
        var nodes = ReadArray(root, "nodes").Select(node => new GraphNodeResponse(ReadString(node, "name"), ReadString(node, "name"), "model", ReadOptionalString(node, "relation"))).ToArray();
        var edges = ReadArray(root, "edges").Select(edge => new GraphEdgeResponse(ReadString(edge, "from"), ReadString(edge, "to"), ReadOptionalString(edge, "confidence") ?? "explicit")).ToArray();
        return (nodes, edges);
    }
    private static FreshnessResponse[] ParseFreshness(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        using var document = JsonDocument.Parse(json);
        return ReadArray(document.RootElement, "sources").Select(source => new FreshnessResponse(ReadString(source, "name"), ReadString(source, "loaded_at"), ReadNumber(source, "warn_after_minutes"), ReadNumber(source, "error_after_minutes"))).ToArray();
    }
    private static TestResultResponse[] ParseTests(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        using var document = JsonDocument.Parse(json);
        return ReadArray(document.RootElement, "results").Select(result => new TestResultResponse(ReadString(result, "name"), ReadString(result, "status"), ReadOptionalString(result, "quality") ?? "run", (long)ReadNumber(result, "elapsed_ms"))).ToArray();
    }
    private static JsonElement.ArrayEnumerator ReadArray(JsonElement root, string name) => root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array ? value.EnumerateArray() : throw new ArgumentException($"Artifact must contain array '{name}'.");
    private static string ReadString(JsonElement value, string name) => ReadOptionalString(value, name) ?? throw new ArgumentException($"Artifact field '{name}' is required.");
    private static string? ReadOptionalString(JsonElement value, string name) { foreach (var property in value.EnumerateObject()) if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase) && property.Value.ValueKind == JsonValueKind.String) return property.Value.GetString(); return null; }
    private static double ReadNumber(JsonElement value, string name) { foreach (var property in value.EnumerateObject()) if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase) && property.Value.TryGetDouble(out var number)) return number; throw new ArgumentException($"Artifact field '{name}' is required."); }
}
