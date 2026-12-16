using System.Text.Json;
using DataBuildra.Artifacts;
using DataBuildra.Core;
using Xunit;

namespace DataBuildra.Tests;

public sealed class ArtifactTests
{
    private static readonly string[] LargeSourceColumns = ["id", "value"];
    [Fact]
    public void ImportsOnlySupportedDbtManifestRelations()
    {
        const string json = """{"metadata":{"dbt_schema_version":"https://schemas.getdbt.com/dbt/manifest/v12.json"},"nodes":{"model.demo.orders":{"unique_id":"model.demo.orders","relation_name":"\"analytics\".\"orders\""}}}""";
        var manifest = DbtArtifactImport.ReadManifest(json);
        Assert.Equal(DbtArtifactImport.SupportedManifestSchema, manifest.SchemaVersion);
        Assert.Equal("\"analytics\".\"orders\"", manifest.Relations["model.demo.orders"]);
    }

    [Fact]
    public void RejectsUnsupportedOrIncompleteDbtManifest()
    {
        Assert.Throws<BuildException>(() => DbtArtifactImport.ReadManifest("""{"metadata":{"dbt_schema_version":"https://schemas.getdbt.com/dbt/manifest/v11.json"},"nodes":{}}"""));
        Assert.Throws<BuildException>(() => DbtArtifactImport.ReadManifest("""{"metadata":{"dbt_schema_version":"https://schemas.getdbt.com/dbt/manifest/v12.json"},"nodes":{"x":{}}}"""));
        Assert.Throws<BuildException>(() => DbtArtifactImport.ReadManifest("{"));
    }
    [Fact]
    public void DeferredDbtRelationsRequireNativeTwoPartRelations()
    {
        const string supported = """{"metadata":{"dbt_schema_version":"https://schemas.getdbt.com/dbt/manifest/v12.json"},"nodes":{"model.demo.orders":{"unique_id":"model.demo.orders","relation_name":"\"analytics\".\"orders\""}}}""";
        var relations = DbtArtifactImport.ReadDeferredModelRelations(supported);
        Assert.Equal(new Relation("analytics", "orders"), relations["orders"]);
        const string catalog = """{"metadata":{"dbt_schema_version":"https://schemas.getdbt.com/dbt/manifest/v12.json"},"nodes":{"model.demo.orders":{"unique_id":"model.demo.orders","relation_name":"\"database\".\"analytics\".\"orders\""}}}""";
        Assert.Throws<BuildException>(() => DbtArtifactImport.ReadDeferredModelRelations(catalog));
    }
    [Theory]
    [InlineData("manifest.valid.json", ArtifactSchemas.ManifestFileName)]
    [InlineData("run_results.valid.json", ArtifactSchemas.RunResultsFileName)]
    public void PublicFixtureConformsToArtifactContract(string fixture, string artifactName)
    {
        var resourceName = typeof(ArtifactTests).Assembly.GetManifestResourceNames()
            .SingleOrDefault(name => name.EndsWith($"Fixtures.Artifacts.{fixture}", StringComparison.Ordinal))
            ?? throw new InvalidOperationException($"Embedded artifact fixture '{fixture}' is missing.");
        using var stream = typeof(ArtifactTests).Assembly.GetManifestResourceStream(resourceName)!;
        using var reader = new StreamReader(stream);
        var content = reader.ReadToEnd();

        ArtifactSchemas.Validate(artifactName, content);
        using var document = JsonDocument.Parse(content);
        Assert.Equal(ArtifactSchemas.Version, document.RootElement.GetProperty("schema_version").GetInt32());
    }

    [Fact]
    public async Task StoreUsesAtomicReplacementAndRedactsSensitiveValues()
    {
        var root = Directory.CreateTempSubdirectory("databuildra-artifacts-");
        try
        {
            var store = new AtomicFileArtifactStore(root.FullName);
            await store.WriteAsync(new ArtifactDocument("logs/run.json", "{\"message\":\"first\",\"password\":\"do-not-write\"}"), default);
            await store.WriteAsync(new ArtifactDocument("logs/run.json", "{\"message\":\"second\",\"connection\":\"Password=do-not-write\"}"), default);

            var output = await File.ReadAllTextAsync(Path.Combine(root.FullName, "logs", "run.json"));
            Assert.Contains("second", output, StringComparison.Ordinal);
            Assert.Contains("[REDACTED]", output, StringComparison.Ordinal);
            Assert.DoesNotContain("do-not-write", output, StringComparison.Ordinal);
            Assert.Empty(Directory.EnumerateFiles(root.FullName, "*.tmp", SearchOption.AllDirectories));
        }
        finally { root.Delete(true); }
    }

    [Fact]
    public void ManifestAndRunResultsContainVersionedRequiredFields()
    {
        var project = new Project("demo", ".", "dev", [], new Dictionary<string, Relation>());
        var model = new Model("orders", "models/orders.sql", new Relation("dbo", "orders"), Materialization.View, "select 1", []);
        var manifest = ArtifactBuilder.Manifest(project, [new CompiledModel(model, "SELECT 1", [])]);
        var runResults = ArtifactBuilder.RunResults("run", [new NodeResult("orders", NodeStatus.Success, 10)]);

        ArtifactSchemas.Validate(manifest.Name, manifest.Json);
        ArtifactSchemas.Validate(runResults.Name, runResults.Json);
    }

    [Fact]
    public void CatalogAndSourcesAreVersionedAndDbtExportRoundTripsThroughRestrictedImport()
    {
        var project = new Project("demo", ".", "dev", [], new Dictionary<string, Relation>(),
            new Dictionary<string, SourceDefinition> { ["orders"] = new("orders", new Relation("raw", "orders"), Columns: ["id", "value"], Owner: "data") });
        var model = new Model("orders", "models/orders.sql", new Relation("analytics", "orders"), Materialization.View, "select 1", []);
        var plan = new[] { new CompiledModel(model, "SELECT 1", []) };

        ArtifactSchemas.Validate(ArtifactSchemas.CatalogFileName, ArtifactBuilder.Catalog(project).Json);
        ArtifactSchemas.Validate(ArtifactSchemas.SourcesFileName, ArtifactBuilder.Sources(project).Json);
        var exported = DbtArtifactExport.Manifest(project, plan);
        var imported = DbtArtifactImport.ReadDeferredModelRelations(exported.Json);
        Assert.Equal(new Relation("analytics", "orders"), imported["orders"]);
    }

    [Fact]
    public async Task StoreRejectsCorruptionAndConcurrentWritesLeaveValidJson()
    {
        var root = Directory.CreateTempSubdirectory("databuildra-artifacts-concurrency-");
        try
        {
            var store = new AtomicFileArtifactStore(root.FullName);
            await Assert.ThrowsAnyAsync<JsonException>(() => Task.Run(() => ArtifactSchemas.Validate(ArtifactSchemas.ManifestFileName, "{")));
            await Task.WhenAll(Enumerable.Range(0, 24).Select(i => store.WriteAsync(
                new ArtifactDocument(ArtifactSchemas.RunResultsFileName,
                    $"{{\"schema_version\":1,\"run_id\":\"{i}\",\"started_at_utc\":\"2026-01-01T00:00:00Z\",\"completed_at_utc\":\"2026-01-01T00:00:01Z\",\"status\":\"success\",\"elapsed_ms\":1,\"results\":[]}}"), default).AsTask()));
            var output = await File.ReadAllTextAsync(Path.Combine(root.FullName, ArtifactSchemas.RunResultsFileName));
            ArtifactSchemas.Validate(ArtifactSchemas.RunResultsFileName, output);
            Assert.Empty(Directory.EnumerateFiles(root.FullName, "*.tmp", SearchOption.AllDirectories));
        }
        finally { root.Delete(true); }
    }

    [Fact]
    public async Task LargeArtifactPersistsWithoutChangingSchema()
    {
        var root = Directory.CreateTempSubdirectory("databuildra-artifacts-large-");
        try
        {
            var sources = Enumerable.Range(0, 25_000).Select(i => new { name = $"source_{i}", relation = "raw.orders", columns = LargeSourceColumns }).ToArray();
            var json = JsonSerializer.Serialize(new { schema_version = ArtifactSchemas.Version, sources });
            await new AtomicFileArtifactStore(root.FullName).WriteAsync(new ArtifactDocument(ArtifactSchemas.SourcesFileName, json), default);
            var persisted = await File.ReadAllTextAsync(Path.Combine(root.FullName, ArtifactSchemas.SourcesFileName));
            ArtifactSchemas.Validate(ArtifactSchemas.SourcesFileName, persisted);
            Assert.Equal(25_000, JsonDocument.Parse(persisted).RootElement.GetProperty("sources").GetArrayLength());
        }
        finally { root.Delete(true); }
    }
}
