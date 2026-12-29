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

    [Fact]
    public void RejectsDatabasePathInSiblingWithSamePrefix()
    {
        using var fixture = new DbtFixture();
        var sibling = Path.GetFileName(fixture.Root) + "-outside";
        File.WriteAllText(Path.Combine(fixture.Root, "profiles.yml"),
            "warehouse:\n  target: dev\n  outputs:\n    dev: { type: duckdb, path: '../" + sibling + "/data.duckdb', schema: analytics }\n");
        var error = Assert.Throws<BuildException>(() => DbtProjectLoader.Load(fixture.Root));
        Assert.Equal("dbt DuckDB path escapes the project directory.", error.Message);
    }

    [Fact]
    public void ImportsExecutableSnapshotDefinition()
    {
        using var fixture = new DbtFixture();
        File.WriteAllText(Path.Combine(fixture.Root, "snapshots/orders.sql"), "{% snapshot orders %}\n{{ config(target_schema='snapshots', unique_key='id', strategy='timestamp', updated_at='updated_at') }}\nselect id, updated_at from raw.orders\n{% endsnapshot %}");

        var imported = DbtProjectImporter.Import(fixture.Root);
        var snapshot = Assert.Single(imported.Snapshots);
        Assert.Equal("orders", snapshot.Name);
        Assert.Equal("id", snapshot.UniqueKey);
        Assert.Equal("timestamp", snapshot.Strategy);
        Assert.Equal("updated_at", snapshot.ChangeColumn);
        Assert.Contains("select id, updated_at", snapshot.SourceSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("{{", snapshot.SourceSql, StringComparison.Ordinal);
    }

    [Fact]
    public void LoadsDbtSnapshotIntoExecutableProject()
    {
        using var fixture = new DbtFixture();
        File.WriteAllText(Path.Combine(fixture.Root, "snapshots/orders.sql"), "{% snapshot orders %}\n{{ config(target_schema=target.schema, unique_key='id', strategy='check', check_cols=['id']) }}\nselect id, id as updated_at from {{ ref('orders') }}\n{% endsnapshot %}");

        var loaded = DbtProjectLoader.Load(fixture.Root);

        var snapshot = Assert.Single(loaded.Project.SnapshotDefinitions!);
        Assert.Equal("orders", snapshot.Key);
        Assert.Equal("analytics", snapshot.Value.Relation.Schema);
        Assert.Contains("analytics.orders", snapshot.Value.SourceSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("{{", snapshot.Value.SourceSql, StringComparison.Ordinal);
        Assert.Contains("test:orders", snapshot.Value.BuildDependencies!);
    }

    [Theory]
    [InlineData("postgres", "postgres", "Host=localhost;Port=1433;Database=warehouse;Username=alice;Password=secret;Search Path=analytics")]
    [InlineData("sqlserver", "sqlserver", "Server=localhost,1433;Database=warehouse;User ID=alice;Password=secret;Encrypt=True;TrustServerCertificate=False")]
    public void BuildsExecutableServerProfile(string type, string expectedAdapter, string expectedConnection)
    {
        using var fixture = new DbtFixture();
        File.WriteAllText(Path.Combine(fixture.Root, "profiles.yml"), $"warehouse:\n  target: dev\n  outputs:\n    dev: {{ type: {type}, host: localhost, server: localhost, port: 1433, database: warehouse, dbname: warehouse, user: alice, password: secret, schema: analytics }}\n");

        var loaded = DbtProjectLoader.Load(fixture.Root);

        Assert.Equal(expectedAdapter, loaded.Profile.Adapter);
        Assert.Equal(expectedConnection, loaded.ConnectionString);
    }

    [Fact]
    public void ResolvesAllowedEnvironmentVariablesWithoutLoggingSecrets()
    {
        const string variable = "DATABUILDRA_P411_PASSWORD";
        Environment.SetEnvironmentVariable(variable, "secret");
        try
        {
            using var fixture = new DbtFixture();
            File.WriteAllText(Path.Combine(fixture.Root, "profiles.yml"), "warehouse:\n  target: dev\n  outputs:\n    dev: { type: postgres, host: localhost, dbname: warehouse, user: alice, password: \"{{ env_var('DATABUILDRA_P411_PASSWORD') }}\", schema: analytics }\n");
            var loaded = DbtProjectLoader.Load(fixture.Root, allowedEnvironmentVariables: new HashSet<string> { variable });
            Assert.Contains("Password=secret", loaded.ConnectionString);
        }
        finally { Environment.SetEnvironmentVariable(variable, null); }
    }

    [Fact]
    public void LoadsProfileFromExternalDirectoryAndHonorsExplicitTarget()
    {
        using var fixture = new DbtFixture();
        var external = Directory.CreateTempSubdirectory("databuildra-profiles-");
        try
        {
            File.Delete(Path.Combine(fixture.Root, "profiles.yml"));
            File.WriteAllText(Path.Combine(external.FullName, "profiles.yml"), """
                warehouse:
                  target: dev
                  outputs:
                    dev: { type: duckdb, path: external.duckdb, schema: analytics }
                    ci: { type: duckdb, path: ci.duckdb, schema: ci }
                """);

            var imported = DbtProjectImporter.Import(fixture.Root, "ci", external.FullName);

            Assert.Equal("ci", imported.Target.Name);
            Assert.Equal("ci", imported.Target.Schema);
            Assert.Equal("ci.duckdb", imported.Target.Path);
        }
        finally { external.Delete(true); }
    }

    [Fact]
    public void MissingExternalProfilesFileFailsClearly()
    {
        using var fixture = new DbtFixture();
        var external = Directory.CreateTempSubdirectory("databuildra-profiles-");
        try
        {
            var error = Assert.Throws<BuildException>(() => DbtProjectImporter.Import(fixture.Root, profilesDirectory: external.FullName));
            Assert.Contains("Missing, linked or oversized file: profiles.yml", error.Message);
        }
        finally { external.Delete(true); }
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
