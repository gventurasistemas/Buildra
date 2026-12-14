using System.Collections.Immutable;
using System.Diagnostics;
using DataBuildra.Adapters.DuckDb;
using DataBuildra.Compiler;
using DataBuildra.Core;
using Xunit;

namespace DataBuildra.CompatibilityTests;

public sealed class CompatibilityHarnessTests
{
    [Fact]
    public void ComparatorAcceptsEquivalentNormalizedResults()
    {
        var reference = Snapshot("SELECT id\r\nFROM orders", [Row(("id", 1)), Row(("id", 1))], null);
        var candidate = Snapshot("SELECT id\nFROM orders", [Row(("id", 1)), Row(("id", 1))], null);

        var report = CompatibilityComparer.Compare(reference, candidate);

        Assert.True(report.Equivalent);
        Assert.Empty(report.Differences);
    }

    [Fact]
    public void ComparatorReportsDeliberateSqlSchemaRowAndErrorDivergences()
    {
        var reference = Snapshot("SELECT id FROM orders", [Row(("id", 1)), Row(("id", null))], "missing relation");
        var candidate = new CompatibilitySnapshot("simple", "SELECT name FROM orders", [new CompatibilityColumn("id", "text", true)], [Row(("id", 1))], null);

        var report = CompatibilityComparer.Compare(reference, candidate);

        Assert.False(report.Equivalent);
        Assert.Equal(["error", "rows", "schema", "sql"], report.Differences.Select(difference => difference.Area).Order());
    }

    [Fact]
    public async Task ReferenceRunnerNeverFabricatesAnUnavailableReferenceResult()
    {
        var runner = new ReferenceRunner(null);

        await Assert.ThrowsAsync<ReferenceUnavailableException>(() => runner.RunAsync("fixtures/simple_model", CancellationToken.None));
        Assert.False(runner.IsAvailable);
        Assert.Contains("fixtures/simple_model", CompatibilityFixtures.Identified);
    }

    [Fact]
    public async Task ConfiguredReferenceRunnerPerformsRealSqlSchemaAndDataComparison()
    {
        var options = ReferenceRunnerOptions.FromEnvironment();
        if (options is null)
        {
            Assert.Null(options);
            return;
        }

        var fixture = Environment.GetEnvironmentVariable("DATABUILDRA_DBT_REFERENCE_FIXTURE");
        Assert.False(string.IsNullOrWhiteSpace(fixture));
        var reference = await new ReferenceRunner(options).RunAsync(fixture!, CancellationToken.None);
        var sql = ModelCompiler.Compile(new Project("candidate", ".", "duckdb", [new Model("simple_model", "models/simple_model.sql", new Relation("main", "simple_model"), Materialization.Table, "select 1 as id, 'reference' as name", [], null)], new Dictionary<string, Relation>(), new Dictionary<string, SourceDefinition>())).Single().Sql;
        var candidateData = await ReferenceRunner.ReadDuckDbAsync(options.DatabasePath, sql, CancellationToken.None);
        var candidate = new CompatibilitySnapshot(reference.Scenario, sql, candidateData.Schema, candidateData.Rows, null);

        var report = CompatibilityComparer.Compare(reference, candidate);

        Assert.True(report.Equivalent, report.ToJson());
        Assert.Equal(2, reference.Schema.Length);
        Assert.Single(reference.Rows);
    }

    [Fact]
    public async Task ConfiguredDbtReferenceMatchesNativeDuckDbIncrementalDataAsync()
    {
        var options = ReferenceRunnerOptions.FromEnvironment();
        if (options is null) return;

        var fixture = Path.Combine(Path.GetTempPath(), $"databuildra-p2824-{Guid.NewGuid():N}");
        var referenceDatabase = Path.Combine(fixture, "reference.duckdb");
        var nativeDatabase = Path.Combine(fixture, "native.duckdb");
        Directory.CreateDirectory(Path.Combine(fixture, "models"));
        try
        {
            await File.WriteAllTextAsync(Path.Combine(fixture, "dbt_project.yml"), "name: p2824_reference\nprofile: p2824_reference\nmodel-paths: [\"models\"]\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "profiles.yml"), $"p2824_reference:\n  target: dev\n  outputs:\n    dev:\n      type: duckdb\n      path: '{referenceDatabase.Replace("\\", "/", StringComparison.Ordinal)}'\n      threads: 1\n");
            await File.WriteAllTextAsync(Path.Combine(fixture, "models", "orders.sql"), "{{ config(materialized='incremental', unique_key='id', incremental_strategy='delete+insert') }}\n{% if is_incremental() %}\nselect 1 as id, 11 as amount union all select 2 as id, 20 as amount\n{% else %}\nselect 1 as id, 10 as amount\n{% endif %}\n");

            await RunDbtAsync(options.ExecutablePath, fixture, CancellationToken.None);
            await RunDbtAsync(options.ExecutablePath, fixture, CancellationToken.None);
            var reference = await ReferenceRunner.ReadDuckDbAsync(referenceDatabase, "SELECT id, amount FROM main.orders ORDER BY id", CancellationToken.None);

            var adapter = new DuckDbAdapter($"Data Source={nativeDatabase}");
            await adapter.MaterializeAsync(Incremental("SELECT 1 AS id, 10 AS amount", IncrementalStrategy.Append, []), CancellationToken.None);
            await adapter.MaterializeAsync(Incremental("SELECT 1 AS id, 11 AS amount UNION ALL SELECT 2, 20", IncrementalStrategy.DeleteInsert, ["id"]), CancellationToken.None);
            var candidate = await ReferenceRunner.ReadDuckDbAsync(nativeDatabase, "SELECT id, amount FROM analytics.orders ORDER BY id", CancellationToken.None);

            var report = CompatibilityComparer.Compare(
                new CompatibilitySnapshot("incremental", "incremental-delete-insert", reference.Schema, reference.Rows, null),
                new CompatibilitySnapshot("incremental", "incremental-delete-insert", candidate.Schema, candidate.Rows, null));
            Assert.True(report.Equivalent, report.ToJson());
        }
        finally
        {
            if (Directory.Exists(fixture)) Directory.Delete(fixture, true);
        }
    }

    private static async Task RunDbtAsync(string executable, string fixture, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo(executable) { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true, CreateNoWindow = true };
        start.ArgumentList.Add("run"); start.ArgumentList.Add("--project-dir"); start.ArgumentList.Add(fixture); start.ArgumentList.Add("--profiles-dir"); start.ArgumentList.Add(fixture); start.ArgumentList.Add("--target"); start.ArgumentList.Add("dev"); start.ArgumentList.Add("--no-send-anonymous-usage-stats"); start.ArgumentList.Add("--log-level"); start.ArgumentList.Add("error");
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Unable to start the configured dbt reference executable.");
        var stdout = process.StandardOutput.ReadToEndAsync(cancellationToken); var stderr = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        if (process.ExitCode != 0) throw new InvalidOperationException($"dbt incremental run failed with exit code {process.ExitCode}: {await stderr}\n{await stdout}");
    }

    private static CompiledModel Incremental(string sql, IncrementalStrategy strategy, IReadOnlyList<string> keys) =>
        new(new Model("orders", "models/orders.sql", new Relation("analytics", "orders"), Materialization.Incremental, sql, [], new IncrementalConfig(keys, strategy)), sql, []);

    private static CompatibilitySnapshot Snapshot(string sql, ImmutableArray<ImmutableDictionary<string, object?>> rows, string? error) =>
        new("simple", sql, [new CompatibilityColumn("id", "integer", true)], rows, error);

    private static ImmutableDictionary<string, object?> Row((string Name, object? Value) value) =>
        ImmutableDictionary<string, object?>.Empty.Add(value.Name, value.Value);
}
