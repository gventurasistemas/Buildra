using System.Text.Json;
using DataBuildra.Artifacts;
using DataBuildra.Core;
using Xunit;

namespace DataBuildra.Tests;

public sealed class ArtifactTests
{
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
