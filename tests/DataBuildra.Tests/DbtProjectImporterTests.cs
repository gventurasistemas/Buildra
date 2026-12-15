using System.Security.Cryptography;
using DataBuildra.Core;
using DataBuildra.Loader;
using Xunit;

namespace DataBuildra.Tests;

public sealed class DbtProjectImporterTests
{
    [Fact]
    public void ImportsDeclarativeProjectAndLeavesEveryInputUnchanged()
    {
        using var fixture = new DbtFixture();
        var before = fixture.Hashes();

        var project = DbtProjectImporter.Import(fixture.Root);

        Assert.Equal("sales", project.Name);
        Assert.Equal("warehouse", project.Profile);
        Assert.Equal("dev", project.Target.Name);
        Assert.Equal("duckdb", project.Target.Type);
        Assert.Equal("models", Assert.Single(project.ModelPaths));
        Assert.Equal("seeds", Assert.Single(project.SeedPaths));
        Assert.Equal("macros", Assert.Single(project.MacroPaths));
        Assert.Equal("snapshots", Assert.Single(project.SnapshotPaths));
        Assert.Equal("usd", project.Vars["currency"]);
        var configuration = Assert.Single(project.Configurations);
        Assert.Equal("models/sales/staging", configuration.Path);
        Assert.Equal("table", configuration.Settings["materialized"]);
        var source = Assert.Single(project.Sources);
        Assert.Equal("raw", source.Name);
        Assert.Equal("orders", Assert.Single(source.Tables).Name);
        Assert.Contains(source.Tables[0].Tests, test => test.Name == "not_null");
        var model = Assert.Single(project.Models);
        Assert.Equal("orders", model.Name);
        Assert.Contains(model.Tests, test => test.Name == "unique");
        Assert.Equal(before, fixture.Hashes());
    }

    [Fact]
    public void RejectsNonScalarVarsExplicitly()
    {
        using var fixture = new DbtFixture("vars:\n  currencies: [usd, brl]\n");

        var error = Assert.Throws<BuildException>(() => DbtProjectImporter.Import(fixture.Root));

        Assert.Equal("Only scalar dbt vars and test arguments are supported.", error.Message);
    }

    private sealed class DbtFixture : IDisposable
    {
        public DbtFixture(string? vars = null)
        {
            Root = Directory.CreateTempSubdirectory("databuildra-dbt-import-").FullName;
            Write("dbt_project.yml", "name: sales\nconfig-version: 2\nprofile: warehouse\nmodel-paths: [models]\nseed-paths: [seeds]\nmacro-paths: [macros]\nsnapshot-paths: [snapshots]\ntest-paths: [tests]\n" + (vars ?? "vars: { currency: usd }\n") + "tags: [finance]\nmodels:\n  sales:\n    staging:\n      +materialized: table\n");
            Write("profiles.yml", """
                warehouse:
                  target: dev
                  outputs:
                    dev: { type: duckdb, path: ignored.duckdb, schema: analytics }
                """);
            Write("models/schema.yml", """
                version: 2
                sources:
                  - name: raw
                    schema: landing
                    tables:
                      - name: orders
                        tests: [not_null]
                models:
                  - name: orders
                    tags: [finance]
                    columns:
                      - name: id
                        data_tests:
                          - unique: { config: error }
                """);
            Write("models/orders.sql", "select 1 as id");
            Write("seeds/orders.csv", "id\n1\n");
            Write("macros/util.sql", "{% macro util() %}1{% endmacro %}");
            Write("snapshots/orders.sql", "{% snapshot orders %}select 1{% endsnapshot %}");
        }
        public string Root { get; }
        public Dictionary<string, string> Hashes() => Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories).OrderBy(path => path, StringComparer.Ordinal).ToDictionary(path => Path.GetRelativePath(Root, path), path => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))), StringComparer.Ordinal);
        private void Write(string relativePath, string contents) { var path = Path.Combine(Root, relativePath); Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllText(path, contents); }
        public void Dispose() => Directory.Delete(Root, true);
    }
}
