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

public enum DifferentialResultStatus { Passed, Failed, NotTested }

public sealed record DifferentialCommandEvidence(string Command, int ExitCode, string StandardOutput, string StandardError);

public sealed record DifferentialExecution(
    CompatibilitySnapshot Snapshot,
    ImmutableArray<DifferentialCommandEvidence> Commands,
    ImmutableArray<string> Dag,
    ImmutableDictionary<string, string> Artifacts);

public sealed record DifferentialHarnessReport(
    string Scenario,
    DifferentialResultStatus Status,
    CompatibilityReport? Comparison,
    ImmutableArray<CompatibilityDifference> Differences,
    string? Limitation)
{
    public string ToJson() => JsonSerializer.Serialize(this);
}

public static class DifferentialHarness
{
    public static DifferentialHarnessReport Compare(DifferentialExecution reference, DifferentialExecution candidate)
    {
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(candidate);
        var comparison = CompatibilityComparer.Compare(reference.Snapshot, candidate.Snapshot);
        var differences = comparison.Differences.ToBuilder();
        if (reference.Commands.IsEmpty || candidate.Commands.IsEmpty)
            differences.Add(new CompatibilityDifference("commands", "Required command evidence is missing."));
        AddCommandFailures("reference", reference.Commands, differences);
        AddCommandFailures("databuildra", candidate.Commands, differences);
        if (!reference.Dag.OrderBy(edge => edge, StringComparer.Ordinal).SequenceEqual(candidate.Dag.OrderBy(edge => edge, StringComparer.Ordinal)))
            differences.Add(new CompatibilityDifference("dag", "Dependency edges differ."));
        if (!reference.Artifacts.Keys.OrderBy(key => key, StringComparer.Ordinal).SequenceEqual(candidate.Artifacts.Keys.OrderBy(key => key, StringComparer.Ordinal)))
            differences.Add(new CompatibilityDifference("artifacts", "Artifact sets differ."));
        else if (reference.Artifacts.IsEmpty || candidate.Artifacts.IsEmpty)
            differences.Add(new CompatibilityDifference("artifacts", "Required differential artifacts are missing."));
        var allDifferences = differences.ToImmutable();
        return new DifferentialHarnessReport(reference.Snapshot.Scenario,
            allDifferences.IsEmpty ? DifferentialResultStatus.Passed : DifferentialResultStatus.Failed,
            comparison, allDifferences, null);
    }

    public static DifferentialHarnessReport NotTested(string scenario, string limitation) =>
        new(scenario, DifferentialResultStatus.NotTested, null, ImmutableArray<CompatibilityDifference>.Empty, limitation);

    private static void AddCommandFailures(string side, ImmutableArray<DifferentialCommandEvidence> commands, ImmutableArray<CompatibilityDifference>.Builder differences)
    {
        foreach (var command in commands.Where(command => command.ExitCode != 0))
            differences.Add(new CompatibilityDifference("exit-code", $"{side} command '{command.Command}' exited with {command.ExitCode}."));
    }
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

    private static string NormalizeSql(string sql) => CompatibilityNormalizer.SqlWhitespace(sql);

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
                .ToDictionary(pair => pair.Key, pair => CompatibilityNormalizer.UtcValue(pair.Value), StringComparer.Ordinal));
            counts[normalized] = counts.TryGetValue(normalized, out var count) ? count + 1 : 1;
        }
        return counts.ToImmutableDictionary(StringComparer.Ordinal);
    }
}

public static class CompatibilityNormalizer
{
    // Deliberately does not collapse internal whitespace: it can be observable in literals or comments.
    public static string SqlWhitespace(string sql) => sql.Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd();

    public static string RemoveIsolatedDuckDbCatalog(string sql, string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        var catalog = Path.GetFileNameWithoutExtension(databasePath);
        if (string.IsNullOrWhiteSpace(catalog)) throw new ArgumentException("A database file name is required.", nameof(databasePath));
        return sql.Replace($"\"{catalog}\".", string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    public static object? UtcValue(object? value) => value switch
    {
        DateTimeOffset offset => offset.ToUniversalTime().ToString("O"),
        DateTime dateTime => dateTime.ToUniversalTime().ToString("O"),
        _ => value
    };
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
        => (await RunWithEvidenceAsync(fixturePath, cancellationToken)).Snapshot;

    public async Task<DifferentialExecution> RunWithEvidenceAsync(string fixturePath, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!IsAvailable) throw new ReferenceUnavailableException("A fixed dbt reference executable is required for differential execution.");
        if (!Directory.Exists(fixturePath)) throw new DirectoryNotFoundException($"Reference fixture was not found: {fixturePath}");
        var targetPath = Path.Combine(fixturePath, "target");
        var commands = ImmutableArray.CreateBuilder<DifferentialCommandEvidence>();
        foreach (var command in new[] { "parse", "compile", "run", "build", "test" })
            commands.Add(await ExecuteAsync(command, fixturePath, targetPath, cancellationToken));

        using var manifest = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(targetPath, "manifest.json"), cancellationToken));
        var models = manifest.RootElement.GetProperty("nodes").EnumerateObject().Select(property => property.Value)
            .Where(value => value.GetProperty("unique_id").GetString()?.StartsWith("model.", StringComparison.Ordinal) == true)
            .ToArray();
        var node = models.Length == 1
            ? models[0]
            : throw new InvalidDataException("Differential fixture must select exactly one dbt model.");
        var sql = node.GetProperty("compiled_code").GetString() ?? throw new InvalidDataException("Reference manifest lacks compiled_code.");
        var relation = node.GetProperty("relation_name").GetString() ?? throw new InvalidDataException("Reference manifest lacks relation_name.");
        var data = await ReadDuckDbAsync(options!.DatabasePath, $"SELECT * FROM {relation}", cancellationToken);
        var dag = manifest.RootElement.GetProperty("nodes").EnumerateObject()
            .SelectMany(property => property.Value.GetProperty("depends_on").GetProperty("nodes").EnumerateArray()
                .Select(parent => $"{property.Name}->{parent.GetString()}"))
            .OrderBy(edge => edge, StringComparer.Ordinal)
            .ToImmutableArray();
        return new DifferentialExecution(
            new CompatibilitySnapshot(Path.GetFileName(fixturePath), sql, data.Schema, data.Rows, null),
            commands.ToImmutable(), dag, await HashArtifactsAsync(targetPath, cancellationToken));
    }

    private async Task<DifferentialCommandEvidence> ExecuteAsync(string command, string projectPath, string targetPath, CancellationToken cancellationToken)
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
        try
        {
            var stdout = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var stderr = process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);
            var evidence = new DifferentialCommandEvidence(command, process.ExitCode, await stdout, await stderr);
            if (process.ExitCode != 0)
                throw new InvalidOperationException($"dbt {command} failed with exit code {process.ExitCode}: {evidence.StandardError}\n{evidence.StandardOutput}");
            return evidence;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
            throw;
        }
    }

    private static async Task<ImmutableDictionary<string, string>> HashArtifactsAsync(string targetPath, CancellationToken cancellationToken)
    {
        var artifacts = ImmutableDictionary.CreateBuilder<string, string>(StringComparer.Ordinal);
        foreach (var path in Directory.EnumerateFiles(targetPath, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(targetPath, path).Replace('\\', '/');
            artifacts.Add(relative, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(await File.ReadAllBytesAsync(path, cancellationToken))));
        }
        return artifacts.ToImmutable();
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
