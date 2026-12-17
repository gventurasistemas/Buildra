using DataBuildra.Core;
using DataBuildra.Advanced;
using DataBuildra.Loader;
using DataBuildra.Sdk;
using Xunit;

namespace DataBuildra.Tests;

public sealed class LoaderTests
{
    [Fact]
    public async Task SdkLoaderDiscoversModelsWithoutDatabaseAccess()
    {
        using var fixture = new ProjectFixture("name: sales\nconfig_version: 1\nprofile: warehouse\n", "staging", "orders", "SELECT 1");
        var loader = new ProjectLoader();
        Assert.IsAssignableFrom<IProjectLoader>(loader);
        var definition = await loader.LoadAsync(new ProjectLoadRequest(fixture.Root), CancellationToken.None);

        var node = Assert.Single(definition.Nodes);
        Assert.Equal("sales.model.orders", node.Value);
    }

    [Fact]
    public void AppliesDefaultsThenFolderThenModelOverride()
    {
        const string yaml = """
            name: sales
            config_version: 1
            profile: warehouse
            defaults: {schema: default_schema, materialized: table}
            models:
              staging: {schema: staging_schema}
            model_overrides:
              orders: {schema: model_schema, materialized: view}
            """;
        using var fixture = new ProjectFixture(yaml, "staging", "orders", "SELECT 1");

        var model = Assert.Single(ProjectLoader.Load(fixture.Root).Models);

        Assert.Equal("[model_schema].[orders]", model.Relation.Sql);
        Assert.Equal(Materialization.View, model.Materialization);
    }

    [Fact]
    public void LoadsDeclarativeVersionedContractsAndRejectsUnknownLatest()
    {
        const string yaml = """
            name: sales
            config_version: 1
            profile: warehouse
            contracts:
              orders:
                enforced: true
                latest: "2"
                versions:
                  - version: "1"
                    columns: [{name: id, data_type: bigint, nullable: false}]
                  - version: "2"
                    columns: [{name: id, data_type: bigint, nullable: false}, {name: status, data_type: varchar(20), nullable: true}]
            """;
        using var fixture = new ProjectFixture(yaml, "staging", "orders", "SELECT 1");
        var definitions = ProjectLoader.LoadAdvancedDefinitions(fixture.Root);
        var contract = definitions.Contracts["orders"];
        Assert.Equal("2", contract.LatestVersion);
        Assert.Equal(2, contract.Versions.Count);
        Assert.Equal("status", contract.Versions[1].Contract.Columns[1].Name);

        File.WriteAllText(Path.Combine(fixture.Root, "databuildra.yml"), yaml.Replace("latest: \"2\"", "latest: \"3\"", StringComparison.Ordinal));
        Assert.Throws<BuildException>(() => ProjectLoader.LoadAdvancedDefinitions(fixture.Root));
    }

    [Fact]
    public void LoadsDeclarativeAccessGroupsAndRejectsUnknownLevel()
    {
        const string yaml = """
            name: sales
            config_version: 1
            profile: warehouse
            access:
              orders: {level: private, group: finance}
            """;
        using var fixture = new ProjectFixture(yaml, "staging", "orders", "SELECT 1");
        var definitions = ProjectLoader.LoadAdvancedDefinitions(fixture.Root);
        Assert.Equal(ResourceAccess.Private, definitions.Access["orders"].Access);
        Assert.Equal("finance", definitions.Access["orders"].Group);

        File.WriteAllText(Path.Combine(fixture.Root, "databuildra.yml"), yaml.Replace("private", "restricted", StringComparison.Ordinal));
        Assert.Throws<BuildException>(() => ProjectLoader.LoadAdvancedDefinitions(fixture.Root));
    }

    [Fact]
    public void LoadsDeclarativeExposuresAndRejectsUnknownDependency()
    {
        const string yaml = """
            name: sales
            config_version: 1
            profile: warehouse
            exposures:
              dashboard: {kind: dashboard, owner_name: Analytics, owner_email: analytics@example.test, url: https://example.test/dashboard, depends_on: [orders]}
            """;
        using var fixture = new ProjectFixture(yaml, "staging", "orders", "SELECT 1");
        var exposure = ProjectLoader.LoadAdvancedDefinitions(fixture.Root).Exposures["dashboard"];
        Assert.Equal(ExposureKind.Dashboard, exposure.Kind);
        Assert.Equal("Analytics", exposure.Owner.Name);
        Assert.Single(exposure.DependsOn);

        File.WriteAllText(Path.Combine(fixture.Root, "databuildra.yml"), yaml.Replace("orders]", "missing]", StringComparison.Ordinal));
        Assert.Throws<BuildException>(() => ProjectLoader.LoadAdvancedDefinitions(fixture.Root));
    }

    [Fact]
    public void LoadsDeclarativeMetricsAndRejectsUnknownModel()
    {
        const string yaml = """
            name: sales
            config_version: 1
            profile: warehouse
            metrics:
              revenue: {model: orders, measure: amount}
            """;
        using var fixture = new ProjectFixture(yaml, "staging", "orders", "SELECT 1");
        var metric = ProjectLoader.LoadAdvancedDefinitions(fixture.Root).Metrics["revenue"];
        Assert.Equal("orders", metric.Model);
        Assert.Equal("amount", metric.Measure);

        File.WriteAllText(Path.Combine(fixture.Root, "databuildra.yml"), yaml.Replace("orders", "missing", StringComparison.Ordinal));
        Assert.Throws<BuildException>(() => ProjectLoader.LoadAdvancedDefinitions(fixture.Root));
    }

    [Fact]
    public void LoadsGlobalHooksWithoutReadingSecrets()
    {
        const string yaml = "name: sales\nconfig_version: 1\nprofile: warehouse\non_run_start: ['CREATE SCHEMA IF NOT EXISTS audit']\non_run_end: ['INSERT INTO audit.events VALUES (1)']\n";
        using var fixture = new ProjectFixture(yaml, "staging", "orders", "SELECT 1");

        var project = ProjectLoader.Load(fixture.Root);

        Assert.Equal("CREATE SCHEMA IF NOT EXISTS audit", Assert.Single(project.OnRunStart!));
        Assert.Equal("INSERT INTO audit.events VALUES (1)", Assert.Single(project.OnRunEnd!));
    }

    [Theory]
    [InlineData("name: sales\nname: duplicate\nconfig_version: 1\nprofile: warehouse\n")]
    [InlineData("name: sales\nconfig_version: 1\nprofile: warehouse\nunknown_option: true\n")]
    public void RejectsDuplicateOrUnknownYamlKeys(string yaml)
    {
        using var fixture = new ProjectFixture(yaml, "staging", "orders", "SELECT 1");

        var error = Assert.Throws<BuildException>(() => ProjectLoader.Load(fixture.Root));

        Assert.Equal("Invalid YAML: databuildra.yml", error.Message);
    }

    [Fact]
    public void ProfileRetainsEnvironmentHandleWithoutReadingSecret()
    {
        const string secret = "Server=local;Password=never-log-this";
        const string variable = "DATABUILDRA_P07_TEST_SECRET";
        using var fixture = new ProjectFixture("name: sales\nconfig_version: 1\nprofile: warehouse\n", "staging", "orders", "SELECT 1");
        File.WriteAllText(Path.Combine(fixture.Root, "profiles.yml"), """
            warehouse:
              target: dev
              outputs:
                dev:
                  adapter: sqlserver
                  connection_string_env: DATABUILDRA_P07_TEST_SECRET
                  timeout_seconds: 60
            """);
        Environment.SetEnvironmentVariable(variable, secret);
        try
        {
            var profile = ProjectLoader.LoadProfile(ProjectLoader.Load(fixture.Root));

            Assert.Equal(variable, profile.ConnectionStringEnv);
            Assert.DoesNotContain(secret, profile.ToString());
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
        }
    }

    [Fact]
    public void TrustServerCertificateRequiresExplicitLocalDevelopmentTarget()
    {
        using var fixture = new ProjectFixture("name: sales\nconfig_version: 1\nprofile: warehouse\n", "staging", "orders", "SELECT 1");
        File.WriteAllText(Path.Combine(fixture.Root, "profiles.yml"), """
            warehouse:
              target: dev
              outputs:
                dev:
                  adapter: sqlserver
                  connection_string_env: DATABUILDRA_CONNECTION_STRING
                  timeout_seconds: 60
                  local_development: true
                  trust_cert: true
            """);

        var profile = ProjectLoader.LoadProfile(ProjectLoader.Load(fixture.Root));

        Assert.True(profile.LocalDevelopment);
        Assert.True(profile.TrustCert);
        File.WriteAllText(Path.Combine(fixture.Root, "profiles.yml"), """
            warehouse:
              target: dev
              outputs:
                dev:
                  adapter: sqlserver
                  connection_string_env: DATABUILDRA_CONNECTION_STRING
                  timeout_seconds: 60
                  trust_cert: true
            """);
        Assert.Throws<BuildException>(() => ProjectLoader.LoadProfile(ProjectLoader.Load(fixture.Root)));
    }

    [Theory]
    [InlineData("postgres")]
    [InlineData("duckdb")]
    public void AcceptsRegisteredNonSqlServerAdapterProfiles(string adapter)
    {
        using var fixture = new ProjectFixture("name: sales\nconfig_version: 1\nprofile: warehouse\n", "staging", "orders", "SELECT 1");
        File.WriteAllText(Path.Combine(fixture.Root, "profiles.yml"), $"""
            warehouse:
              target: dev
              outputs:
                dev:
                  adapter: {adapter}
                  connection_string_env: DATABUILDRA_CONNECTION_STRING
                  timeout_seconds: 60
            """);

        Assert.Equal(adapter, ProjectLoader.LoadProfile(ProjectLoader.Load(fixture.Root)).Adapter);
    }

    [Fact]
    public void RejectsMissingProjectDirectory()
    {
        var missing = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

        Assert.Throws<BuildException>(() => ProjectLoader.Load(missing));
    }

    private sealed class ProjectFixture : IDisposable
    {
        public ProjectFixture(string yaml, string folder, string name, string sql)
        {
            var root = Directory.CreateTempSubdirectory("databuildra-loader-");
            Root = root.FullName;
            File.WriteAllText(Path.Combine(Root, "databuildra.yml"), yaml);
            var models = Directory.CreateDirectory(Path.Combine(Root, "models", folder));
            File.WriteAllText(Path.Combine(models.FullName, name + ".sql"), sql);
        }

        public string Root { get; }

        public void Dispose() => Directory.Delete(Root, true);
    }
}
