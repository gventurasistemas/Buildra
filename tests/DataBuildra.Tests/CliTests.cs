using System.Diagnostics;
using System.Collections.Immutable;
using DataBuildra.Adapters.Abstractions;
using DataBuildra.Adapters.DuckDb;
using DataBuildra.Compiler;
using DataBuildra.Core;
using DataBuildra.Graph;
using DataBuildra.Loader;
using DataBuildra.State;
using Xunit;

namespace DataBuildra.Tests;

public sealed class CliTests
{
    [Fact]
    public async Task DeclaredProcedureRequiresOptInAndValidModelDependencies()
    {
        var parent = Directory.CreateTempSubdirectory("databuildra-procedure-");
        var directory = Path.Combine(parent.FullName, "sample");
        try
        {
            Assert.Equal(0, (await RunAsync("init", directory)).ExitCode);
            var config = Path.Combine(directory, "databuildra.yml");
            var original = await File.ReadAllTextAsync(config);
            await File.WriteAllTextAsync(config, original + "\nprocedures:\n  refresh:\n    schema: ops\n    name: refresh_cube\n    depends_on: [example]\n");
            var project = ProjectLoader.Load(directory);
            Assert.Equal("refresh_cube", project.Procedures!["refresh"].Relation.Name);
            Assert.Equal("example", Assert.Single(project.Procedures["refresh"].DependsOn));
            var refused = await RunAsync("build", "--project-dir", directory, "--apply");
            Assert.NotEqual(0, refused.ExitCode);
            Assert.Contains("--allow-procedures", refused.StandardError, StringComparison.Ordinal);
            var selected = await RunAsync("build", "--project-dir", directory, "--apply", "--allow-procedures", "--select", "example");
            Assert.NotEqual(0, selected.ExitCode);
            Assert.Contains("do not support select or exclude", selected.StandardError, StringComparison.Ordinal);
            await File.WriteAllTextAsync(config, original + "\nprocedures:\n  refresh:\n    schema: ops\n    name: refresh_cube\n    parameters: { force: true }\n");
            Assert.Throws<BuildException>(() => ProjectLoader.Load(directory));
            await File.WriteAllTextAsync(config, original + "\nprocedures:\n  refresh:\n    schema: ops\n    name: refresh_cube\n    depends_on: [missing]\n");
            Assert.Throws<BuildException>(() => ProjectLoader.Load(directory));
        }
        finally { parent.Delete(true); }
    }

    [Fact]
    public async Task InitThenParseAndSelectWorkWithoutDatabaseAccess()
    {
        var parent = Directory.CreateTempSubdirectory("databuildra-cli-");
        var project = Path.Combine(parent.FullName, "sample");
        try
        {
            var init = await RunAsync("init", project);
            await File.WriteAllTextAsync(Path.Combine(project, "models", "staging", "example.sql"), "{{ config(tags='finance') }}\nSELECT 1 AS id\n");
            Directory.CreateDirectory(Path.Combine(project, "models", "marts"));
            await File.WriteAllTextAsync(Path.Combine(project, "models", "marts", "summary.sql"), "SELECT id FROM {{ ref('example') }}\n");
            var parse = await RunAsync("parse", "--project-dir", project, "--log-format", "json");
            var list = await RunAsync("list", "--project-dir", project, "--select", "example");
            var pathList = await RunAsync("list", "--project-dir", project, "--select", "path:models/staging/example.sql");
            var tagList = await RunAsync("list", "--project-dir", project, "--select", "tag:finance");
            var fqnList = await RunAsync("list", "--project-dir", project, "--select", "fqn:sample.model.example");
            var dependentList = await RunAsync("list", "--project-dir", project, "--select", "summary");
            var downstreamList = await RunAsync("list", "--project-dir", project, "--select", "example+");
            var upstreamList = await RunAsync("list", "--project-dir", project, "--select", "+summary");
            var excludedDependency = await RunAsync("list", "--project-dir", project, "--select", "summary", "--exclude", "example");
            Assert.Equal(0, init.ExitCode);
            Assert.Equal(0, parse.ExitCode);
            Assert.Equal(0, list.ExitCode);
            Assert.Equal(0, pathList.ExitCode);
            Assert.Equal(0, tagList.ExitCode);
            Assert.Equal(0, fqnList.ExitCode);
            Assert.Equal(0, dependentList.ExitCode);
            Assert.Equal(0, downstreamList.ExitCode);
            Assert.Equal(0, upstreamList.ExitCode);
            Assert.Equal(2, excludedDependency.ExitCode);
            Assert.Contains("example", list.StandardOutput, StringComparison.Ordinal);
            Assert.Contains("example", pathList.StandardOutput, StringComparison.Ordinal);
            Assert.Contains("example", tagList.StandardOutput, StringComparison.Ordinal);
            Assert.Contains("example", fqnList.StandardOutput, StringComparison.Ordinal);
            Assert.Contains("example", dependentList.StandardOutput, StringComparison.Ordinal);
            Assert.Contains("summary", dependentList.StandardOutput, StringComparison.Ordinal);
            Assert.Contains("summary", downstreamList.StandardOutput, StringComparison.Ordinal);
            Assert.Contains("example", upstreamList.StandardOutput, StringComparison.Ordinal);
            Assert.Contains("requires an excluded dependency", excludedDependency.StandardError, StringComparison.Ordinal);
        }
        finally { parent.Delete(true); }
    }

    [Fact]
    public async Task ParseRejectsInvalidGovernanceDefinitionsBeforePlanning()
    {
        var parent = Directory.CreateTempSubdirectory("databuildra-governance-");
        try
        {
            var project = Path.Combine(parent.FullName, "sample");
            Assert.Equal(0, (await RunAsync("init", project)).ExitCode);
            var config = Path.Combine(project, "databuildra.yml");
            await File.AppendAllTextAsync(config, "\nexposures:\n  dashboard:\n    kind: dashboard\n    owner_name: team\n    owner_email: team@example.test\n    url: not-a-url\n    depends_on: [example]\n");
            var result = await RunAsync("parse", "--project-dir", project);
            Assert.Equal(2, result.ExitCode);
            Assert.Contains("absolute http(s) URL", result.StandardError, StringComparison.Ordinal);
        }
        finally { parent.Delete(true); }
    }

    [Fact]
    public async Task InvalidArgumentsReturnUsageExitCode()
    {
        var result = await RunAsync("run", "--project-dir", "examples/sales");
        Assert.Equal(2, result.ExitCode);
        Assert.Contains("--apply", result.StandardError, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StateModifiedSelectsChangedModelsAndTheirFingerprintDependentsAsync()
    {
        var parent = Directory.CreateTempSubdirectory("databuildra-cli-state-");
        var projectDirectory = Path.Combine(parent.FullName, "sample");
        try
        {
            Assert.Equal(0, (await RunAsync("init", projectDirectory)).ExitCode);
            Directory.CreateDirectory(Path.Combine(projectDirectory, "models", "marts"));
            await File.WriteAllTextAsync(Path.Combine(projectDirectory, "models", "marts", "summary.sql"), "SELECT id FROM {{ ref('example') }}");
            var baselineProject = ProjectLoader.Load(projectDirectory);
            var baselinePlan = DependencyGraph.Sort(ModelCompiler.Compile(baselineProject));
            var fingerprints = StatePlanner.Fingerprints(baselinePlan, baselineProject.Name, "sqlserver", "databuildra-0.1.0-alpha.1");
            var nodes = baselinePlan.Select(model => new NodeId(baselineProject.Name, NodeKind.Model, model.Model.Name)).ToImmutableArray();
            var store = new SqliteStateStore(Path.Combine(projectDirectory, "target", "state.db"));
            await store.WriteAsync(new StateSnapshot("baseline", nodes, fingerprints), default);
            await File.WriteAllTextAsync(Path.Combine(projectDirectory, "models", "staging", "example.sql"), "SELECT 2 AS id");

            var result = await RunAsync("list", "--project-dir", projectDirectory, "--select", "state:modified", "--state-version", "baseline");

            Assert.Equal(0, result.ExitCode);
            Assert.Contains("example", result.StandardOutput, StringComparison.Ordinal);
            Assert.Contains("summary", result.StandardOutput, StringComparison.Ordinal);
        }
        finally { parent.Delete(true); }
    }

    [Fact]
    public async Task DeferredStateResolvesOnlyAuthorizedPriorRelationAsync()
    {
        var parent = Directory.CreateTempSubdirectory("databuildra-cli-defer-");
        var projectDirectory = Path.Combine(parent.FullName, "sample");
        try
        {
            Assert.Equal(0, (await RunAsync("init", projectDirectory)).ExitCode);
            await File.WriteAllTextAsync(Path.Combine(projectDirectory, "models", "staging", "example.sql"), "SELECT id FROM {{ ref('prior_orders') }}");
            var prior = new NodeId("previous", NodeKind.Model, "prior_orders");
            var store = new SqliteStateStore(Path.Combine(projectDirectory, "target", "state.db"));
            await store.WriteAsync(new StateSnapshot("production", [prior], Relations: ImmutableDictionary<string, StateRelation>.Empty.Add(prior.Value, new StateRelation("analytics", "orders"))), default);

            var result = await RunAsync("compile", "--project-dir", projectDirectory, "--defer-state-version", "production");

            Assert.Equal(0, result.ExitCode);
            var sql = await File.ReadAllTextAsync(Path.Combine(projectDirectory, "target", "compiled", "example.sql"));
            Assert.Contains("[analytics].[orders]", sql, StringComparison.Ordinal);
        }
        finally { parent.Delete(true); }
    }

    [Fact]
    public async Task DeferredDbtManifestResolvesSupportedRelationsThroughTheCliAsync()
    {
        var parent = Directory.CreateTempSubdirectory("databuildra-cli-dbt-manifest-");
        var projectDirectory = Path.Combine(parent.FullName, "sample");
        try
        {
            Assert.Equal(0, (await RunAsync("init", projectDirectory)).ExitCode);
            await File.WriteAllTextAsync(Path.Combine(projectDirectory, "models", "staging", "example.sql"), "SELECT id FROM {{ ref('prior_orders') }}");
            var manifest = Path.Combine(parent.FullName, "manifest.json");
            await File.WriteAllTextAsync(manifest, """{"metadata":{"dbt_schema_version":"https://schemas.getdbt.com/dbt/manifest/v12.json"},"nodes":{"model.previous.prior_orders":{"unique_id":"model.previous.prior_orders","relation_name":"\"analytics\".\"orders\""}}}""");

            var result = await RunAsync("compile", "--project-dir", projectDirectory, "--defer-manifest", manifest);

            Assert.Equal(0, result.ExitCode);
            var sql = await File.ReadAllTextAsync(Path.Combine(projectDirectory, "target", "compiled", "example.sql"));
            Assert.Contains("[analytics].[orders]", sql, StringComparison.Ordinal);
        }
        finally { parent.Delete(true); }
    }

    [Fact]
    public async Task DebugSelectsDuckDbThroughTheProfileRegistryAsync()
    {
        var parent = Directory.CreateTempSubdirectory("databuildra-cli-duckdb-");
        var project = Path.Combine(parent.FullName, "sample");
        var database = Path.Combine(parent.FullName, "sample.duckdb");
        const string variable = "DATABUILDRA_P28_22_DUCKDB";
        try
        {
            Assert.Equal(0, (await RunAsync("init", project)).ExitCode);
            await File.WriteAllTextAsync(Path.Combine(project, "profiles.yml"), """
                warehouse:
                  target: dev
                  outputs:
                    dev:
                      adapter: duckdb
                      connection_string_env: DATABUILDRA_P28_22_DUCKDB
                      timeout_seconds: 60
                """);
            Environment.SetEnvironmentVariable(variable, $"Data Source={database}");

            var debug = await RunAsync("debug", "--project-dir", project, "--log-format", "json");

            Assert.Equal(0, debug.ExitCode);
            Assert.Contains("\"adapter\":\"duckdb\"", debug.StandardOutput, StringComparison.Ordinal);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
            parent.Delete(true);
        }
    }

    [Fact]
    public async Task RunExecutesConfiguredGlobalHooksAgainstDuckDbAsync()
    {
        var parent = Directory.CreateTempSubdirectory("databuildra-cli-hooks-");
        var project = Path.Combine(parent.FullName, "sample");
        var database = Path.Combine(parent.FullName, "sample.duckdb");
        const string variable = "DATABUILDRA_P28_27_DUCKDB";
        try
        {
            Assert.Equal(0, (await RunAsync("init", project)).ExitCode);
            await File.WriteAllTextAsync(Path.Combine(project, "profiles.yml"), """
                warehouse:
                  target: dev
                  outputs:
                    dev:
                      adapter: duckdb
                      connection_string_env: DATABUILDRA_P28_27_DUCKDB
                      timeout_seconds: 60
                """);
            await File.WriteAllTextAsync(Path.Combine(project, "databuildra.yml"), """
                name: sample
                config_version: 1
                profile: warehouse
                models:
                  staging: {schema: staging, materialized: view}
                on_run_start: ["CREATE SCHEMA staging; CREATE SCHEMA audit; CREATE TABLE audit.events (phase varchar)"]
                on_run_end: ["INSERT INTO audit.events VALUES ('end')"]
                """);
            Environment.SetEnvironmentVariable(variable, $"Data Source={database}");

            var result = await RunAsync("run", "--project-dir", project, "--apply", "--log-format", "json");

            var adapter = new DuckDbAdapter($"Data Source={database}");
            await using var session = await adapter.OpenSessionAsync(default);
            Assert.Equal(0, result.ExitCode);
            Assert.Single(await session.QueryAsync(new AdapterCommand("SELECT phase FROM audit.events", ImmutableArray<AdapterParameter>.Empty), default));
            var snapshot = await new SqliteStateStore(Path.Combine(project, "target", "state.db")).ReadAsync("current", default);
            Assert.Equal("example", Assert.Single(snapshot!.Nodes).Name);
            Assert.Equal("[staging].[example]", snapshot.Relations!.Single().Value.ToRelation().Sql);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
            parent.Delete(true);
        }
    }

    [Fact]
    public async Task RunCompilesIncrementalModelsAgainstTheLiveDuckDbCatalogAsync()
    {
        var parent = Directory.CreateTempSubdirectory("databuildra-cli-runtime-");
        var project = Path.Combine(parent.FullName, "sample");
        var database = Path.Combine(parent.FullName, "sample.duckdb");
        const string variable = "DATABUILDRA_HF05_DUCKDB";
        try
        {
            Assert.Equal(0, (await RunAsync("init", project)).ExitCode);
            await File.WriteAllTextAsync(Path.Combine(project, "profiles.yml"), """
                warehouse:
                  target: dev
                  outputs:
                    dev:
                      adapter: duckdb
                      connection_string_env: DATABUILDRA_HF05_DUCKDB
                      timeout_seconds: 60
                """);
            await File.WriteAllTextAsync(Path.Combine(project, "databuildra.yml"), """
                name: sample
                config_version: 1
                profile: warehouse
                models:
                  staging: {schema: analytics, materialized: incremental}
                """);
            await File.WriteAllTextAsync(Path.Combine(project, "models", "staging", "example.sql"), "{% set probe = run_query('SELECT 7 AS value') %}{% statement ensure %}CREATE SCHEMA IF NOT EXISTS analytics{% endstatement %}{% if is_incremental() %}SELECT 2 AS id{% else %}SELECT 1 AS id{% endif %}");
            Environment.SetEnvironmentVariable(variable, $"Data Source={database}");

            var firstRun = await RunAsync("run", "--project-dir", project, "--apply");
            Assert.True(firstRun.ExitCode == 0, firstRun.StandardError);
            var adapter = new DuckDbAdapter($"Data Source={database}");
            await using var session = await adapter.OpenSessionAsync(default);
            Assert.Equal(1L, Convert.ToInt64((await session.QueryAsync(new AdapterCommand("SELECT id FROM analytics.example", ImmutableArray<AdapterParameter>.Empty), default)).Single().Values["id"], System.Globalization.CultureInfo.InvariantCulture));
            await session.DisposeAsync();
            var secondRun = await RunAsync("run", "--project-dir", project, "--apply");
            Assert.True(secondRun.ExitCode == 0, secondRun.StandardError + secondRun.StandardOutput);
            await using var afterSecond = await adapter.OpenSessionAsync(default);
            Assert.Equal([1L, 2L], (await afterSecond.QueryAsync(new AdapterCommand("SELECT id FROM analytics.example ORDER BY id", ImmutableArray<AdapterParameter>.Empty), default)).Select(row => Convert.ToInt64(row.Values["id"], System.Globalization.CultureInfo.InvariantCulture)));
            await afterSecond.DisposeAsync();
            Assert.Equal(0, (await RunAsync("run", "--project-dir", project, "--apply", "--full-refresh")).ExitCode);
            await using var afterRefresh = await adapter.OpenSessionAsync(default);
            Assert.Equal(1L, Convert.ToInt64((await afterRefresh.QueryAsync(new AdapterCommand("SELECT id FROM analytics.example", ImmutableArray<AdapterParameter>.Empty), default)).Single().Values["id"], System.Globalization.CultureInfo.InvariantCulture));
        }
        finally { Environment.SetEnvironmentVariable(variable, null); parent.Delete(true); }
    }

    [Fact]
    public async Task BuildExecutesSeedsSnapshotsModelsTestsAndHooksInOnePlanAsync()
    {
        var parent = Directory.CreateTempSubdirectory("databuildra-cli-build-");
        var project = Path.Combine(parent.FullName, "sample");
        var database = Path.Combine(parent.FullName, "sample.duckdb");
        const string variable = "DATABUILDRA_P28_27_BUILD_DUCKDB";
        try
        {
            Assert.Equal(0, (await RunAsync("init", project)).ExitCode);
            await File.WriteAllTextAsync(Path.Combine(project, "profiles.yml"), """
                warehouse:
                  target: dev
                  outputs:
                    dev:
                      adapter: duckdb
                      connection_string_env: DATABUILDRA_P28_27_BUILD_DUCKDB
                      timeout_seconds: 60
                      schema: analytics
                      allow_store_failures: true
                """);
            await File.WriteAllTextAsync(Path.Combine(project, "databuildra.yml"), """
                name: sample
                config_version: 1
                profile: warehouse
                models:
                  staging: {schema: staging, materialized: view}
                model_tests:
                  example: [{column: id, kind: not_null}]
                snapshots:
                  item_history: {unique_key: id, strategy: timestamp, updated_at: updated_at, schema: snap, source_sql: "SELECT id, updated_at FROM raw.items"}
                on_run_start: ["CREATE SCHEMA IF NOT EXISTS staging; CREATE SCHEMA IF NOT EXISTS analytics; CREATE SCHEMA IF NOT EXISTS audit; CREATE SCHEMA IF NOT EXISTS raw; CREATE TABLE IF NOT EXISTS audit.events (phase varchar); CREATE TABLE IF NOT EXISTS raw.items (id integer, updated_at timestamptz); INSERT INTO raw.items SELECT 1, TIMESTAMPTZ '2026-12-14 10:00:00+00' WHERE NOT EXISTS (SELECT 1 FROM raw.items)"]
                on_run_end: ["INSERT INTO audit.events VALUES ('end')"]
                """);
            Directory.CreateDirectory(Path.Combine(project, "seeds"));
            await File.WriteAllTextAsync(Path.Combine(project, "seeds", "orders.csv"), "id,state\n1,open\n");
            Environment.SetEnvironmentVariable(variable, $"Data Source={database}");

            var result = await RunAsync("build", "--project-dir", project, "--apply", "--log-format", "json");

            var adapter = new DuckDbAdapter($"Data Source={database}");
            await using var session = await adapter.OpenSessionAsync(default);
            Assert.Equal(0, result.ExitCode);
            Assert.Single(await session.QueryAsync(new AdapterCommand("SELECT id FROM analytics.orders", ImmutableArray<AdapterParameter>.Empty), default));
            Assert.Single(await session.QueryAsync(new AdapterCommand("SELECT id FROM snap.item_history", ImmutableArray<AdapterParameter>.Empty), default));
            Assert.Single(await session.QueryAsync(new AdapterCommand("SELECT id FROM staging.example", ImmutableArray<AdapterParameter>.Empty), default));
            Assert.Single(await session.QueryAsync(new AdapterCommand("SELECT phase FROM audit.events", ImmutableArray<AdapterParameter>.Empty), default));
            Assert.Contains("seed:orders", result.StandardOutput, StringComparison.Ordinal);
            Assert.Contains("snapshot:item_history", result.StandardOutput, StringComparison.Ordinal);
            Assert.Contains("model:example", result.StandardOutput, StringComparison.Ordinal);
            Assert.Contains("test:example", result.StandardOutput, StringComparison.Ordinal);

        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
            parent.Delete(true);
        }
    }

    [Fact]
    public async Task BuildPhysicallyHonorsSeedSnapshotAndModelDependenciesAsync()
    {
        var parent = Directory.CreateTempSubdirectory("databuildra-cli-build-dag-");
        var project = Path.Combine(parent.FullName, "sample");
        var database = Path.Combine(parent.FullName, "sample.duckdb");
        const string variable = "DATABUILDRA_P28_HF07_BUILD_DUCKDB";
        try
        {
            Assert.Equal(0, (await RunAsync("init", project)).ExitCode);
            await File.WriteAllTextAsync(Path.Combine(project, "profiles.yml"), """
                warehouse:
                  target: dev
                  outputs:
                    dev:
                      adapter: duckdb
                      connection_string_env: DATABUILDRA_P28_HF07_BUILD_DUCKDB
                      timeout_seconds: 60
                      schema: analytics
                """);
            await File.WriteAllTextAsync(Path.Combine(project, "databuildra.yml"), """
                name: sample
                config_version: 1
                profile: warehouse
                models:
                  staging: {schema: staging, materialized: view}
                model_overrides:
                  example: {depends_on: [snapshot:item_history]}
                model_tests:
                  example: [{column: id, kind: not_null}]
                snapshots:
                  item_history: {unique_key: id, strategy: timestamp, updated_at: updated_at, schema: snap, source_sql: "SELECT id, CAST(updated_at AS TIMESTAMPTZ) AS updated_at FROM analytics.snapshot_input", depends_on: [seed:snapshot_input]}
                on_run_start: ["CREATE SCHEMA IF NOT EXISTS staging; CREATE SCHEMA IF NOT EXISTS analytics; CREATE SCHEMA IF NOT EXISTS snap"]
                """);
            await File.WriteAllTextAsync(Path.Combine(project, "models", "staging", "example.sql"), "SELECT id FROM snap.item_history WHERE valid_to_utc IS NULL");
            Directory.CreateDirectory(Path.Combine(project, "seeds"));
            await File.WriteAllTextAsync(Path.Combine(project, "seeds", "snapshot_input.csv"), "id,updated_at\n1,2026-12-14 10:00:00+00\n");
            Environment.SetEnvironmentVariable(variable, $"Data Source={database}");

            var result = await RunAsync("build", "--project-dir", project, "--apply", "--log-format", "json", "--threads", "2");

            var adapter = new DuckDbAdapter($"Data Source={database}");
            await using var session = await adapter.OpenSessionAsync(default);
            Assert.Equal(0, result.ExitCode);
            Assert.Single(await session.QueryAsync(new AdapterCommand("SELECT id FROM staging.example", ImmutableArray<AdapterParameter>.Empty), default));
            Assert.Contains("seed:snapshot_input", result.StandardOutput, StringComparison.Ordinal);
            Assert.Contains("snapshot:item_history", result.StandardOutput, StringComparison.Ordinal);
            Assert.Contains("model:example", result.StandardOutput, StringComparison.Ordinal);
            Assert.Contains("test:example", result.StandardOutput, StringComparison.Ordinal);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
            parent.Delete(true);
        }
    }

    [Fact]
    public async Task BuildSelectingSnapshotIncludesItsRequiredSeedAsync()
    {
        var parent = Directory.CreateTempSubdirectory("databuildra-cli-build-selection-");
        var project = Path.Combine(parent.FullName, "sample");
        var database = Path.Combine(parent.FullName, "sample.duckdb");
        const string variable = "DATABUILDRA_P28_HF07_SELECTION_DUCKDB";
        try
        {
            Assert.Equal(0, (await RunAsync("init", project)).ExitCode);
            await File.WriteAllTextAsync(Path.Combine(project, "profiles.yml"), """
                warehouse:
                  target: dev
                  outputs:
                    dev: {adapter: duckdb, connection_string_env: DATABUILDRA_P28_HF07_SELECTION_DUCKDB, timeout_seconds: 60, schema: analytics}
                """);
            await File.WriteAllTextAsync(Path.Combine(project, "databuildra.yml"), """
                name: sample
                config_version: 1
                profile: warehouse
                models:
                  staging: {schema: staging, materialized: view}
                snapshots:
                  item_history: {unique_key: id, strategy: timestamp, updated_at: updated_at, schema: snap, source_sql: "SELECT id, CAST(updated_at AS TIMESTAMPTZ) AS updated_at FROM analytics.snapshot_input", depends_on: [seed:snapshot_input]}
                on_run_start: ["CREATE SCHEMA IF NOT EXISTS analytics; CREATE SCHEMA IF NOT EXISTS snap"]
                """);
            Directory.CreateDirectory(Path.Combine(project, "seeds"));
            await File.WriteAllTextAsync(Path.Combine(project, "seeds", "snapshot_input.csv"), "id,updated_at\n1,2026-12-14 10:00:00+00\n");
            Environment.SetEnvironmentVariable(variable, $"Data Source={database}");

            var selected = await RunAsync("build", "--project-dir", project, "--apply", "--select", "snapshot:item_history", "--log-format", "json");
            var excluded = await RunAsync("build", "--project-dir", project, "--apply", "--select", "snapshot:item_history", "--exclude", "seed:snapshot_input");

            var adapter = new DuckDbAdapter($"Data Source={database}");
            await using var session = await adapter.OpenSessionAsync(default);
            Assert.Equal(0, selected.ExitCode);
            Assert.Single(await session.QueryAsync(new AdapterCommand("SELECT id FROM snap.item_history", ImmutableArray<AdapterParameter>.Empty), default));
            Assert.Contains("seed:snapshot_input", selected.StandardOutput, StringComparison.Ordinal);
            Assert.Equal(2, excluded.ExitCode);
            Assert.Contains("requires excluded dependency seed:snapshot_input", excluded.StandardError, StringComparison.Ordinal);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
            parent.Delete(true);
        }
    }

    [Fact]
    public async Task BuildQualityFailureBlocksDependentModelAsync()
    {
        var parent = Directory.CreateTempSubdirectory("databuildra-cli-build-failure-");
        var project = Path.Combine(parent.FullName, "sample");
        var database = Path.Combine(parent.FullName, "sample.duckdb");
        const string variable = "DATABUILDRA_P28_27_BUILD_FAILURE_DUCKDB";
        try
        {
            Assert.Equal(0, (await RunAsync("init", project)).ExitCode);
            Directory.CreateDirectory(Path.Combine(project, "models", "marts"));
            await File.WriteAllTextAsync(Path.Combine(project, "profiles.yml"), """
                warehouse:
                  target: dev
                  outputs:
                    dev:
                      adapter: duckdb
                      connection_string_env: DATABUILDRA_P28_27_BUILD_FAILURE_DUCKDB
                      timeout_seconds: 60
                """);
            await File.WriteAllTextAsync(Path.Combine(project, "databuildra.yml"), """
                name: sample
                config_version: 1
                profile: warehouse
                models:
                  staging: {schema: staging, materialized: view}
                  marts: {schema: marts, materialized: view}
                model_tests:
                  example: [{column: id, kind: accepted_values, accepted_values: ['2']}]
                on_run_start: ["CREATE SCHEMA staging; CREATE SCHEMA marts"]
                """);
            await File.WriteAllTextAsync(Path.Combine(project, "models", "marts", "dependent.sql"), "SELECT id FROM {{ ref('example') }}");
            Environment.SetEnvironmentVariable(variable, $"Data Source={database}");

            var result = await RunAsync("build", "--project-dir", project, "--apply", "--log-format", "json");

            var adapter = new DuckDbAdapter($"Data Source={database}");
            await using var session = await adapter.OpenSessionAsync(default);
            Assert.True(result.ExitCode == 1, $"Expected quality failure exit code 1; actual {result.ExitCode}. stderr: {result.StandardError}; stdout: {result.StandardOutput}");
            Assert.Contains("test:example", result.StandardOutput, StringComparison.Ordinal);
            Assert.Contains("model:dependent", result.StandardOutput, StringComparison.Ordinal);
            Assert.Empty(await session.QueryAsync(new AdapterCommand("SELECT table_name FROM information_schema.tables WHERE table_schema = 'marts' AND table_name = 'dependent'", ImmutableArray<AdapterParameter>.Empty), default));
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
            parent.Delete(true);
        }
    }

    [Fact]
    public async Task BuildSelectsSeedResourceWithoutExecutingModelsAsync()
    {
        var parent = Directory.CreateTempSubdirectory("databuildra-cli-build-select-");
        var project = Path.Combine(parent.FullName, "sample");
        var database = Path.Combine(parent.FullName, "sample.duckdb");
        const string variable = "DATABUILDRA_P28_27_BUILD_SELECT_DUCKDB";
        try
        {
            Assert.Equal(0, (await RunAsync("init", project)).ExitCode);
            await File.WriteAllTextAsync(Path.Combine(project, "profiles.yml"), """
                warehouse:
                  target: dev
                  outputs:
                    dev:
                      adapter: duckdb
                      connection_string_env: DATABUILDRA_P28_27_BUILD_SELECT_DUCKDB
                      timeout_seconds: 60
                      schema: analytics
                """);
            Directory.CreateDirectory(Path.Combine(project, "seeds"));
            await File.WriteAllTextAsync(Path.Combine(project, "seeds", "orders.csv"), "id\n1\n");
            Environment.SetEnvironmentVariable(variable, $"Data Source={database}");

            var result = await RunAsync("build", "--project-dir", project, "--apply", "--select", "seed:orders", "--log-format", "json");

            var adapter = new DuckDbAdapter($"Data Source={database}");
            await using var session = await adapter.OpenSessionAsync(default);
            Assert.Equal(0, result.ExitCode);
            Assert.Contains("seed:orders", result.StandardOutput, StringComparison.Ordinal);
            Assert.DoesNotContain("model:example", result.StandardOutput, StringComparison.Ordinal);
            Assert.Single(await session.QueryAsync(new AdapterCommand("SELECT id FROM analytics.orders", ImmutableArray<AdapterParameter>.Empty), default));
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
            parent.Delete(true);
        }
    }

    [Fact]
    public async Task FreshnessQueriesConfiguredDuckDbSourceAsync()
    {
        var parent = Directory.CreateTempSubdirectory("databuildra-cli-freshness-");
        var project = Path.Combine(parent.FullName, "sample");
        var database = Path.Combine(parent.FullName, "sample.duckdb");
        const string variable = "DATABUILDRA_P28_26_DUCKDB";
        try
        {
            Assert.Equal(0, (await RunAsync("init", project)).ExitCode);
            await File.WriteAllTextAsync(Path.Combine(project, "profiles.yml"), """
                warehouse:
                  target: dev
                  outputs:
                    dev:
                      adapter: duckdb
                      connection_string_env: DATABUILDRA_P28_26_DUCKDB
                      timeout_seconds: 60
                """);
            await File.WriteAllTextAsync(Path.Combine(project, "databuildra.yml"), """
                name: sample
                config_version: 1
                profile: warehouse
                sources:
                  raw:
                    schema: raw
                    tables: { orders: orders }
                    freshness:
                      orders: { loaded_at: loaded_at, warn_after_minutes: 60, error_after_minutes: 120 }
                """);
            var adapter = new DuckDbAdapter($"Data Source={database}");
            await using (var session = await adapter.OpenSessionAsync(default))
                await session.ExecuteAsync(new AdapterCommand("CREATE SCHEMA raw; CREATE TABLE raw.orders (loaded_at TIMESTAMPTZ); INSERT INTO raw.orders VALUES (CURRENT_TIMESTAMP)", ImmutableArray<AdapterParameter>.Empty), default);
            Environment.SetEnvironmentVariable(variable, $"Data Source={database}");

            var result = await RunAsync("freshness", "--project-dir", project, "--log-format", "json");

            Assert.Equal(0, result.ExitCode);
            Assert.Contains("\"status\":\"ok\"", result.StandardOutput, StringComparison.Ordinal);
            Assert.Contains("Source is fresh.", result.StandardOutput, StringComparison.Ordinal);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
            parent.Delete(true);
        }
    }

    [Fact]
    public async Task SnapshotExecutesConfiguredDuckDbTimestampHistoryAsync()
    {
        var parent = Directory.CreateTempSubdirectory("databuildra-cli-snapshot-");
        var project = Path.Combine(parent.FullName, "sample");
        var database = Path.Combine(parent.FullName, "sample.duckdb");
        const string variable = "DATABUILDRA_P28_26_SNAPSHOT_DUCKDB";
        try
        {
            Assert.Equal(0, (await RunAsync("init", project)).ExitCode);
            await File.WriteAllTextAsync(Path.Combine(project, "profiles.yml"), """
                warehouse:
                  target: dev
                  outputs:
                    dev:
                      adapter: duckdb
                      connection_string_env: DATABUILDRA_P28_26_SNAPSHOT_DUCKDB
                      timeout_seconds: 60
                """);
            await File.WriteAllTextAsync(Path.Combine(project, "databuildra.yml"), """
                name: sample
                config_version: 1
                profile: warehouse
                snapshots:
                  item_history:
                    strategy: timestamp
                    unique_key: id
                    updated_at: updated_at
                    schema: snap
                    source_sql: "SELECT id, updated_at FROM raw.items"
                """);
            var adapter = new DuckDbAdapter($"Data Source={database}");
            await using (var session = await adapter.OpenSessionAsync(default))
                await session.ExecuteAsync(new AdapterCommand("CREATE SCHEMA raw; CREATE TABLE raw.items (id integer, updated_at TIMESTAMPTZ); INSERT INTO raw.items VALUES (1, TIMESTAMPTZ '2026-12-14 10:00:00+00')", ImmutableArray<AdapterParameter>.Empty), default);
            Environment.SetEnvironmentVariable(variable, $"Data Source={database}");

            var first = await RunAsync("snapshot", "--project-dir", project, "--apply", "--log-format", "json");
            await using (var session = await adapter.OpenSessionAsync(default))
            {
                Assert.Single(await session.QueryAsync(new AdapterCommand("SELECT id FROM snap.item_history", ImmutableArray<AdapterParameter>.Empty), default));
                await session.ExecuteAsync(new AdapterCommand("UPDATE raw.items SET updated_at = TIMESTAMPTZ '2026-12-14 11:00:00+00'", ImmutableArray<AdapterParameter>.Empty), default);
            }
            var second = await RunAsync("snapshot", "--project-dir", project, "--apply", "--log-format", "json");

            await using (var session = await adapter.OpenSessionAsync(default))
                Assert.Equal(2, (await session.QueryAsync(new AdapterCommand("SELECT id FROM snap.item_history", ImmutableArray<AdapterParameter>.Empty), default)).Length);
            Assert.Equal(0, first.ExitCode);
            Assert.Equal(0, second.ExitCode);
            Assert.Contains("snapshotted", second.StandardOutput, StringComparison.Ordinal);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
            parent.Delete(true);
        }
    }

    [Fact]
    public async Task DbtDuckDbProjectRunsThroughCliWithoutChangingInputsAsync()
    {
        var parent = Directory.CreateTempSubdirectory("databuildra-cli-dbt-");
        var project = Path.Combine(parent.FullName, "sample");
        var database = Path.Combine(project, "warehouse.duckdb");
        try
        {
            Directory.CreateDirectory(Path.Combine(project, "models"));
            await File.WriteAllTextAsync(Path.Combine(project, "dbt_project.yml"), "name: sample\nconfig-version: 2\nprofile: warehouse\nmodel-paths: [models]\n");
            await File.WriteAllTextAsync(Path.Combine(project, "profiles.yml"), "warehouse:\n  target: dev\n  outputs:\n    dev: { type: duckdb, path: warehouse.duckdb, schema: main }\n");
            await File.WriteAllTextAsync(Path.Combine(project, "models", "schema.yml"), "version: 2\nsources:\n  - name: raw\n    schema: main\n    tables: [{ name: orders }]\nmodels:\n  - name: report\n    columns: [{ name: id, tests: [not_null, unique] }]\n");
            var model = Path.Combine(project, "models", "report.sql");
            await File.WriteAllTextAsync(model, "select id from {{ source('raw', 'orders') }}");
            var hashes = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var path in Directory.EnumerateFiles(project, "*", SearchOption.AllDirectories))
                hashes.Add(path, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(await File.ReadAllBytesAsync(path))));
            var adapter = new DuckDbAdapter($"Data Source={database}");
            await using (var session = await adapter.OpenSessionAsync(default))
                await session.ExecuteAsync(new AdapterCommand("CREATE TABLE orders (id integer); INSERT INTO orders VALUES (1)", ImmutableArray<AdapterParameter>.Empty), default);

            var parse = await RunAsync("parse", "--project-dir", project);
            var compile = await RunAsync("compile", "--project-dir", project);
            var run = await RunAsync("run", "--project-dir", project, "--apply");
            var test = await RunAsync("test", "--project-dir", project);

            Assert.Equal(0, parse.ExitCode); Assert.Equal(0, compile.ExitCode); Assert.Equal(0, run.ExitCode); Assert.Equal(0, test.ExitCode);
            Assert.Contains("orders", await File.ReadAllTextAsync(Path.Combine(project, "target", "compiled", "report.sql")), StringComparison.OrdinalIgnoreCase);
            foreach (var (path, hash) in hashes) Assert.Equal(hash, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(await File.ReadAllBytesAsync(path))));
        }
        finally { parent.Delete(true); }
    }

    [Fact]
    public async Task DbtProjectMacrosPackagesVarsAndAllowedEnvironmentReachTheCliAsync()
    {
        var parent = Directory.CreateTempSubdirectory("databuildra-cli-dbt-macros-");
        var project = Path.Combine(parent.FullName, "sample");
        var database = Path.Combine(project, "warehouse.duckdb");
        const string variable = "DATABUILDRA_HF03_ALLOWED";
        try
        {
            Directory.CreateDirectory(Path.Combine(project, "models"));
            Directory.CreateDirectory(Path.Combine(project, "macros"));
            Directory.CreateDirectory(Path.Combine(project, "packages", "package_a"));
            await File.WriteAllTextAsync(Path.Combine(project, "dbt_project.yml"), "name: sample\nconfig-version: 2\nprofile: warehouse\nmodel-paths: [models]\nmacro-paths: [macros]\nvars: { suffix: imported }\nmodels:\n  sample:\n    +materialized: table\n");
            await File.WriteAllTextAsync(Path.Combine(project, "profiles.yml"), "warehouse:\n  target: dev\n  outputs:\n    dev: { type: duckdb, path: warehouse.duckdb, schema: main }\n");
            await File.WriteAllTextAsync(Path.Combine(project, "packages.yml"), "allowlist: [package_a]\npackages:\n  - { name: package_a, version: 1.0.0, path: packages/package_a }\n");
            await File.WriteAllTextAsync(Path.Combine(project, "packages", "package_a", "databuildra.package.json"), "{\"name\":\"package_a\",\"namespace\":\"package_a\",\"version\":\"1.0.0\",\"dependencies\":[]}");
            await File.WriteAllTextAsync(Path.Combine(project, "macros", "project_format.sql"), "{% macro project_format(value) %}{{ value }}_{{ var('suffix') }}{% endmacro %}");
            await File.WriteAllTextAsync(Path.Combine(project, "packages", "package_a", "package_format.sql"), "{% macro package_format(value) %}{{ value | upper }}{% endmacro %}");
            await File.WriteAllTextAsync(Path.Combine(project, "models", "report.sql"), "{% from '../package_a/package_format.sql' import package_format %}\nselect '{{ project_format('local') }}' as local_value, '{{ package_format('pkg') }}' as package_value, '{{ adapter.dispatch('package_format', 'package_a')('dispatch') }}' as dispatch_value, '{{ env_var('DATABUILDRA_HF03_ALLOWED') }}' as environment_value");
            Environment.SetEnvironmentVariable(variable, "allowed");

            var blocked = await RunAsync("compile", "--project-dir", project);
            var run = await RunAsync("run", "--project-dir", project, "--apply", "--allow-env", variable);

            Assert.Equal(2, blocked.ExitCode);
            Assert.Contains("not allowed", blocked.StandardError, StringComparison.OrdinalIgnoreCase);
            Assert.True(run.ExitCode == 0, run.StandardError + run.StandardOutput);

            var adapter = new DuckDbAdapter($"Data Source={database}");
            await using var session = await adapter.OpenSessionAsync(default);
            var row = Assert.Single(await session.QueryAsync(new AdapterCommand("SELECT local_value, package_value, dispatch_value, environment_value FROM main.report", ImmutableArray<AdapterParameter>.Empty), default));
            Assert.Equal("local_imported", row.Values["local_value"]);
            Assert.Equal("PKG", row.Values["package_value"]);
            Assert.Equal("DISPATCH", row.Values["dispatch_value"]);
            Assert.Equal("allowed", row.Values["environment_value"]);
            Assert.False(File.Exists(Path.Combine(project, "packages.lock.json")));
        }
        finally { Environment.SetEnvironmentVariable(variable, null); parent.Delete(true); }
    }

    [Fact]
    public async Task SeedOfflineDiscoversNestedCsvFilesWithoutOpeningAnAdapterAsync()
    {
        var parent = Directory.CreateTempSubdirectory("databuildra-cli-seed-offline-");
        var project = Path.Combine(parent.FullName, "sample");
        try
        {
            Assert.Equal(0, (await RunAsync("init", project)).ExitCode);
            var nested = Path.Combine(project, "seeds", "nested");
            Directory.CreateDirectory(nested);
            await File.WriteAllTextAsync(Path.Combine(project, "seeds", "root.csv"), "id\n1\n");
            await File.WriteAllTextAsync(Path.Combine(nested, "child.csv"), "id\n2\n");

            var result = await RunAsync("seed", "--project-dir", project);

            Assert.Equal(0, result.ExitCode);
            Assert.Contains("\"Name\":\"root\"", result.StandardOutput, StringComparison.Ordinal);
            Assert.Contains("\"Name\":\"child\"", result.StandardOutput, StringComparison.Ordinal);
            Assert.DoesNotContain("connection", result.StandardError, StringComparison.OrdinalIgnoreCase);
        }
        finally { parent.Delete(true); }
    }

    [Fact]
    public async Task GovernancePhysicalDiagnostic()
    {
        var parent = Directory.CreateTempSubdirectory("databuildra-governance-diagnostic-");
        var project = Path.Combine(parent.FullName, "sample");
        try
        {
            Assert.Equal(0, (await RunAsync("init", project)).ExitCode);
            await File.WriteAllTextAsync(Path.Combine(project, "profiles.yml"), "warehouse:\n  target: dev\n  outputs:\n    dev: { adapter: duckdb, connection_string_env: DATABUILDRA_GOV_DB, timeout_seconds: 60, schema: analytics }\n");
            await File.WriteAllTextAsync(Path.Combine(project, "databuildra.yml"), "name: sample\nconfig_version: 1\nprofile: warehouse\nmodels:\n  staging: { schema: analytics, materialized: table }\ncontracts:\n  example:\n    enforced: true\n    latest: v1\n    versions:\n      - version: v1\n        columns: [{ name: id, data_type: INTEGER, nullable: true }]\n");
            await File.WriteAllTextAsync(Path.Combine(project, "models", "staging", "example.sql"), "SELECT 1 AS id");
            Environment.SetEnvironmentVariable("DATABUILDRA_GOV_DB", $"Data Source={Path.Combine(project, "warehouse.duckdb")}");
            var build = await RunAsync("build", "--project-dir", project, "--apply");
            Assert.True(build.ExitCode == 0, build.StandardError + build.StandardOutput);
            Assert.True(File.Exists(Path.Combine(project, "target", "governance.json")));
            await File.WriteAllTextAsync(Path.Combine(project, "models", "staging", "example.sql"), "SELECT 1 AS id, 2 AS extra");
            var rejected = await RunAsync("build", "--project-dir", project, "--apply");
            Assert.Equal(2, rejected.ExitCode);
            Assert.Contains("Contract validation failed", rejected.StandardError, StringComparison.Ordinal);
        }
        finally { Environment.SetEnvironmentVariable("DATABUILDRA_GOV_DB", null); parent.Delete(true); }
    }

    private static async Task<ProcessResult> RunAsync(params string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "DataBuildra.Cli.dll"));
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Unable to start CLI.");
        var output = await process.StandardOutput.ReadToEndAsync();
        var error = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        return new ProcessResult(process.ExitCode, output, error);
    }

    private sealed record ProcessResult(int ExitCode, string StandardOutput, string StandardError);
}
