using System.Text.RegularExpressions;
namespace DataBuildra.Core;
public class BuildException(string message) : Exception(message) { }
public sealed class TemplateException(string message, SourceLocation location) : BuildException(message)
{
    public SourceLocation Location { get; } = location;
}
public static partial class Identifier
{
    [GeneratedRegex(@"^[A-Za-z_][A-Za-z0-9_]{0,127}$", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();
    public static string Require(string value) => !string.IsNullOrEmpty(value) && Pattern().IsMatch(value)
        ? value : throw new BuildException("Invalid SQL identifier (use ASCII letters, digits and underscores).");
    public static string Quote(string value) => $"[{Require(value)}]";
}
public sealed record Relation(string Schema, string Name)
{
    public string Sql => $"{Identifier.Quote(Schema)}.{Identifier.Quote(Name)}";
}
public enum Materialization { View, Table, Ephemeral, Incremental }
public enum IncrementalStrategy { Append, Upsert, DeleteInsert }
public sealed record IncrementalConfig(IReadOnlyList<string> UniqueKey, IncrementalStrategy Strategy = IncrementalStrategy.Append, bool FullRefresh = false)
{
    public static IncrementalConfig Append { get; } = new([], IncrementalStrategy.Append);
}
public enum TestSeverity { Warn, Error }
public enum QualityOutcome { NotRun, Passed, Warning, Violation, ExecutionError }
public sealed record DataTest(
    string? Column,
    string Kind,
    TestSeverity Severity = TestSeverity.Error,
    IReadOnlyList<string>? AcceptedValues = null,
    string? RelatedModel = null,
    string? RelatedColumn = null,
    bool StoreFailures = false,
    string? Sql = null);
public sealed record Model(string Name, string Path, Relation Relation, Materialization Materialization,
    string Sql, IReadOnlyList<DataTest> Tests, IncrementalConfig? Incremental = null, IReadOnlySet<string>? Tags = null);
public sealed record Project(string Name, string Root, string Profile, IReadOnlyList<Model> Models,
    IReadOnlyDictionary<string, Relation> Sources, IReadOnlyDictionary<string, SourceDefinition>? SourceDefinitions = null,
    IReadOnlyDictionary<string, SnapshotDefinition>? SnapshotDefinitions = null);
public sealed record CompiledModel(Model Model, string Sql, IReadOnlyList<string> Dependencies);
public sealed record Profile(string Adapter, string ConnectionStringEnv, int TimeoutSeconds, bool LocalDevelopment = false, bool TrustCert = false, bool AllowStoreFailures = false, string Schema = "buildra_analytics");
public enum NodeStatus { Pending, Ready, Running, Success, Failed, Skipped, Cancelled }
public sealed record NodeResult(string Name, NodeStatus Status, long DurationMs, string? Error = null, int Attempts = 0, QualityOutcome Quality = QualityOutcome.NotRun);
public sealed record ExecutionOptions
{
    public ExecutionOptions(bool materialize, bool test, int maxParallelism = 1, bool failFast = false, TimeSpan? nodeTimeout = null, int maxReadOnlyRetries = 0, bool allowStoreFailures = false)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxParallelism, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxReadOnlyRetries, 0);
        if (nodeTimeout is { } timeout && timeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(nodeTimeout));
        Materialize = materialize;
        Test = test;
        MaxParallelism = maxParallelism;
        FailFast = failFast;
        NodeTimeout = nodeTimeout;
        MaxReadOnlyRetries = maxReadOnlyRetries;
        AllowStoreFailures = allowStoreFailures;
    }

    public bool Materialize { get; }
    public bool Test { get; }
    public int MaxParallelism { get; }
    public bool FailFast { get; }
    public TimeSpan? NodeTimeout { get; }
    public int MaxReadOnlyRetries { get; }
    public bool AllowStoreFailures { get; }
}
