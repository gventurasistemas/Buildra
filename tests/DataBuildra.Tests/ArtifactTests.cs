using System.Text.Json;
using DataBuildra.Artifacts;
using DataBuildra.Core;
using Xunit;

namespace DataBuildra.Tests;

public sealed class ArtifactTests
{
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
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Artifacts", fixture);
        var content = File.ReadAllText(path);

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
}
