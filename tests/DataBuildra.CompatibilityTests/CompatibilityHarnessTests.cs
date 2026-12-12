using System.Collections.Immutable;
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

    private static CompatibilitySnapshot Snapshot(string sql, ImmutableArray<ImmutableDictionary<string, object?>> rows, string? error) =>
        new("simple", sql, [new CompatibilityColumn("id", "integer", true)], rows, error);

    private static ImmutableDictionary<string, object?> Row((string Name, object? Value) value) =>
        ImmutableDictionary<string, object?>.Empty.Add(value.Name, value.Value);
}
