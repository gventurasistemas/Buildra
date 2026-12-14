using System.Diagnostics;
using System.Collections.Immutable;
using DataBuildra.Adapters.Abstractions;
using DataBuildra.Adapters.DuckDb;
using Xunit;

namespace DataBuildra.Tests;

public sealed class CliTests
{
    [Fact]
    public async Task InitThenParseAndSelectWorkWithoutDatabaseAccess()
    {
        var parent = Directory.CreateTempSubdirectory("databuildra-cli-");
        var project = Path.Combine(parent.FullName, "sample");
        try
        {
            var init = await RunAsync("init", project);
            await File.WriteAllTextAsync(Path.Combine(project, "models", "staging", "example.sql"), "{% config(tags='finance') %}\nSELECT 1 AS id\n");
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
    public async Task InvalidArgumentsReturnUsageExitCode()
    {
        var result = await RunAsync("run", "--project-dir", "examples/sales");
        Assert.Equal(2, result.ExitCode);
        Assert.Contains("--apply", result.StandardError, StringComparison.Ordinal);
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
