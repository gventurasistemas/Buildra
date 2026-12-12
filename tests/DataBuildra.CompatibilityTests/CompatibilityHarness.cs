using System.Collections.Immutable;
using System.Text.Json;

namespace DataBuildra.CompatibilityTests;

public sealed record CompatibilityColumn(string Name, string Type, bool Nullable);

public sealed record CompatibilitySnapshot(
    string Scenario,
    string CompiledSql,
    ImmutableArray<CompatibilityColumn> Schema,
    ImmutableArray<ImmutableDictionary<string, object?>> Rows,
    string? Error);

public sealed record CompatibilityDifference(string Area, string Message);

public sealed record CompatibilityReport(string Scenario, bool Equivalent, ImmutableArray<CompatibilityDifference> Differences)
{
    public string ToJson() => JsonSerializer.Serialize(this);
}

public static class CompatibilityComparer
{
    public static CompatibilityReport Compare(CompatibilitySnapshot reference, CompatibilitySnapshot candidate)
    {
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(candidate);
        var differences = ImmutableArray.CreateBuilder<CompatibilityDifference>();
        if (!string.Equals(NormalizeSql(reference.CompiledSql), NormalizeSql(candidate.CompiledSql), StringComparison.Ordinal))
            differences.Add(new CompatibilityDifference("sql", "Compiled SQL differs after newline normalization."));
        if (!SchemasEqual(reference.Schema, candidate.Schema))
            differences.Add(new CompatibilityDifference("schema", "Column name, type, or nullability differs."));
        if (!Multiset(reference.Rows).OrderBy(pair => pair.Key).SequenceEqual(Multiset(candidate.Rows).OrderBy(pair => pair.Key)))
            differences.Add(new CompatibilityDifference("rows", "Rows, multiplicity, or null values differ."));
        if (!string.Equals(reference.Error, candidate.Error, StringComparison.Ordinal))
            differences.Add(new CompatibilityDifference("error", "Normalized execution error differs."));
        return new CompatibilityReport(reference.Scenario, differences.Count == 0, differences.ToImmutable());
    }

    private static string NormalizeSql(string sql) => sql.Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd();

    private static bool SchemasEqual(ImmutableArray<CompatibilityColumn> left, ImmutableArray<CompatibilityColumn> right) =>
        left.Length == right.Length && left.Zip(right).All(pair =>
            string.Equals(pair.First.Name, pair.Second.Name, StringComparison.OrdinalIgnoreCase)
            && string.Equals(pair.First.Type, pair.Second.Type, StringComparison.OrdinalIgnoreCase)
            && pair.First.Nullable == pair.Second.Nullable);

    private static ImmutableDictionary<string, int> Multiset(ImmutableArray<ImmutableDictionary<string, object?>> rows)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            var normalized = JsonSerializer.Serialize(row.OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal));
            counts[normalized] = counts.TryGetValue(normalized, out var count) ? count + 1 : 1;
        }
        return counts.ToImmutableDictionary(StringComparer.Ordinal);
    }
}

public interface ICompatibilityRunner
{
    Task<CompatibilitySnapshot> RunAsync(string fixturePath, CancellationToken cancellationToken);
}

public sealed class DataBuildraRunner(Func<string, CancellationToken, Task<CompatibilitySnapshot>> execute) : ICompatibilityRunner
{
    public Task<CompatibilitySnapshot> RunAsync(string fixturePath, CancellationToken cancellationToken) => execute(fixturePath, cancellationToken);
}

public sealed class ReferenceUnavailableException(string message) : InvalidOperationException(message);

public sealed class ReferenceRunner(string? command) : ICompatibilityRunner
{
    public bool IsAvailable => !string.IsNullOrWhiteSpace(command) && File.Exists(command);

    public Task<CompatibilitySnapshot> RunAsync(string fixturePath, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!IsAvailable) throw new ReferenceUnavailableException("A fixed dbt reference executable is required for differential execution.");
        throw new NotSupportedException("Reference process invocation is deliberately deferred until a pinned executable and fixture protocol are supplied.");
    }
}

public static class CompatibilityFixtures
{
    public static ImmutableArray<string> Identified { get; } = ["fixtures/simple_model"];
}
