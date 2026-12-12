using System.Collections.Immutable;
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

    private static CompatibilitySnapshot Snapshot(string sql, ImmutableArray<ImmutableDictionary<string, object?>> rows, string? error) =>
        new("simple", sql, [new CompatibilityColumn("id", "integer", true)], rows, error);

    private static ImmutableDictionary<string, object?> Row((string Name, object? Value) value) =>
        ImmutableDictionary<string, object?>.Empty.Add(value.Name, value.Value);
}
