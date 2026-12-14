using System.Collections.Immutable;
using System.Data.Common;
using System.Diagnostics;
using System.Text.Json;
using DuckDB.NET.Data;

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

public sealed record ReferenceRunnerOptions(
    string ExecutablePath,
    string ProfilesDirectory,
    string DatabasePath,
    string TargetName = "dev")
{
    public static ReferenceRunnerOptions? FromEnvironment()
    {
        var executable = Environment.GetEnvironmentVariable("DATABUILDRA_DBT_REFERENCE_EXECUTABLE");
        var profiles = Environment.GetEnvironmentVariable("DATABUILDRA_DBT_REFERENCE_PROFILES_DIR");
        var database = Environment.GetEnvironmentVariable("DATABUILDRA_DBT_REFERENCE_DATABASE");
        return string.IsNullOrWhiteSpace(executable) || string.IsNullOrWhiteSpace(profiles) || string.IsNullOrWhiteSpace(database)
            ? null
            : new ReferenceRunnerOptions(executable, profiles, database, Environment.GetEnvironmentVariable("DATABUILDRA_DBT_REFERENCE_TARGET") ?? "dev");
    }
}

public sealed class ReferenceRunner(ReferenceRunnerOptions? options) : ICompatibilityRunner
{
    public bool IsAvailable => options is not null && File.Exists(options.ExecutablePath) && Directory.Exists(options.ProfilesDirectory);

    public async Task<CompatibilitySnapshot> RunAsync(string fixturePath, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!IsAvailable) throw new ReferenceUnavailableException("A fixed dbt reference executable is required for differential execution.");
        if (!Directory.Exists(fixturePath)) throw new DirectoryNotFoundException($"Reference fixture was not found: {fixturePath}");
        var targetPath = Path.Combine(fixturePath, "target");
        foreach (var command in new[] { "parse", "compile", "run", "build", "test" })
            await ExecuteAsync(command, fixturePath, targetPath, cancellationToken);

        using var manifest = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(targetPath, "manifest.json"), cancellationToken));
        var models = manifest.RootElement.GetProperty("nodes").EnumerateObject().Select(property => property.Value)
            .Where(value => value.GetProperty("unique_id").GetString()?.StartsWith("model.", StringComparison.Ordinal) == true)
            .ToArray();
        var canonical = models.FirstOrDefault(value => string.Equals(value.GetProperty("name").GetString(), "simple_model", StringComparison.Ordinal));
        var node = canonical.ValueKind == JsonValueKind.Undefined ? models.Single() : canonical;
        var sql = node.GetProperty("compiled_code").GetString() ?? throw new InvalidDataException("Reference manifest lacks compiled_code.");
        var relation = node.GetProperty("relation_name").GetString() ?? throw new InvalidDataException("Reference manifest lacks relation_name.");
        var data = await ReadDuckDbAsync(options!.DatabasePath, $"SELECT * FROM {relation}", cancellationToken);
        return new CompatibilitySnapshot(Path.GetFileName(fixturePath), sql, data.Schema, data.Rows, null);
    }

    private async Task ExecuteAsync(string command, string projectPath, string targetPath, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo(options!.ExecutablePath)
        {
            UseShellExecute = false,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            CreateNoWindow = true
        };
        start.ArgumentList.Add(command);
        start.ArgumentList.Add("--project-dir"); start.ArgumentList.Add(projectPath);
        start.ArgumentList.Add("--profiles-dir"); start.ArgumentList.Add(options.ProfilesDirectory);
        start.ArgumentList.Add("--target"); start.ArgumentList.Add(options.TargetName);
        start.ArgumentList.Add("--target-path"); start.ArgumentList.Add(targetPath);
        start.ArgumentList.Add("--no-send-anonymous-usage-stats");
        start.ArgumentList.Add("--log-level"); start.ArgumentList.Add("error");
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Unable to start the configured dbt reference executable.");
        var stdout = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderr = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"dbt {command} failed with exit code {process.ExitCode}: {await stderr}\n{await stdout}");
    }

    internal static async Task<(ImmutableArray<CompatibilityColumn> Schema, ImmutableArray<ImmutableDictionary<string, object?>> Rows)> ReadDuckDbAsync(string databasePath, string sql, CancellationToken cancellationToken)
    {
        await using var connection = new DuckDBConnection($"DataSource={databasePath}");
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var schema = reader.GetColumnSchema().Select(column => new CompatibilityColumn(column.ColumnName ?? string.Empty, column.DataTypeName ?? column.DataType?.Name ?? "unknown", column.AllowDBNull ?? true)).ToImmutableArray();
        var rows = ImmutableArray.CreateBuilder<ImmutableDictionary<string, object?>>();
        while (await reader.ReadAsync(cancellationToken))
        {
            var row = ImmutableDictionary.CreateBuilder<string, object?>(StringComparer.Ordinal);
            for (var index = 0; index < reader.FieldCount; index++) row[reader.GetName(index)] = await reader.IsDBNullAsync(index, cancellationToken) ? null : reader.GetValue(index);
            rows.Add(row.ToImmutable());
        }
        return (schema, rows.ToImmutable());
    }
}

public static class CompatibilityFixtures
{
    public static ImmutableArray<string> Identified { get; } = ["fixtures/simple_model"];
}
