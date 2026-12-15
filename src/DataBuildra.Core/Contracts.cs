using System.Collections.Immutable;
using System.Text.RegularExpressions;

namespace DataBuildra.Core;

public enum NodeKind
{
    Model,
    Source,
    Test,
    Seed,
    Snapshot
}

[Flags]
public enum RequiredAdapterCapabilities
{
    None = 0,
    Transactions = 1,
    Cancellation = 2,
    ReplaceView = 4,
    TablePromotion = 8,
    Incremental = 16,
    Seed = 32,
    Snapshot = 64,
    Locks = 128
}

public enum DependencySelectionPolicy
{
    IncludeTransitive,
    RequireExplicit
}

public sealed partial record NodeId
{
    public NodeId(string package, NodeKind kind, string name, string? version = null)
    {
        Package = Identifier.Require(package);
        Kind = kind;
        Name = Identifier.Require(name);
        Version = string.IsNullOrWhiteSpace(version)
            ? null
            : VersionPattern().IsMatch(version)
                ? version
                : throw new ArgumentException("Node versions must contain only letters, digits, dots, underscores, or hyphens.", nameof(version));
    }

    public string Package { get; }
    public NodeKind Kind { get; }
    public string Name { get; }
    public string? Version { get; }
    public string Value => Version is null
        ? $"{Package}.{Kind.ToString().ToLowerInvariant()}.{Name}"
        : $"{Package}.{Kind.ToString().ToLowerInvariant()}.{Name}.v{Version}";

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._-]{0,63}$", RegexOptions.CultureInvariant)]
    private static partial Regex VersionPattern();
}

public sealed record SourceLocation
{
    public SourceLocation(string path, int line, int column)
    {
        if (string.IsNullOrWhiteSpace(path) || System.IO.Path.IsPathRooted(path) || line < 1 || column < 1)
            throw new ArgumentOutOfRangeException(nameof(path), "Source locations require a relative path and positive coordinates.");

        Path = path.Replace('\\', '/');
        Line = line;
        Column = column;
    }

    public string Path { get; }
    public int Line { get; }
    public int Column { get; }
}

public enum DiagnosticSeverity
{
    Info,
    Warning,
    Error
}

public sealed record Diagnostic
{
    public Diagnostic(string code, DiagnosticSeverity severity, string message, SourceLocation? location = null)
    {
        Code = Identifier.Require(code);
        Severity = severity;
        Message = string.IsNullOrWhiteSpace(message)
            ? throw new ArgumentException("A diagnostic message is required.", nameof(message))
            : message;
        Location = location;
    }

    public string Code { get; }
    public DiagnosticSeverity Severity { get; }
    public string Message { get; }
    public SourceLocation? Location { get; }
}

public sealed record RunContext
{
    public RunContext(Guid runId, string target, DateTimeOffset startedAtUtc, int maxParallelism, TimeProvider clock)
    {
        if (runId == Guid.Empty) throw new ArgumentException("A run ID is required.", nameof(runId));
        if (startedAtUtc.Offset != TimeSpan.Zero) throw new ArgumentException("Run timestamps must be UTC.", nameof(startedAtUtc));
        ArgumentOutOfRangeException.ThrowIfLessThan(maxParallelism, 1);

        RunId = runId;
        Target = Identifier.Require(target);
        StartedAtUtc = startedAtUtc;
        MaxParallelism = maxParallelism;
        Clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    public Guid RunId { get; }
    public string Target { get; }
    public DateTimeOffset StartedAtUtc { get; }
    public int MaxParallelism { get; }
    public TimeProvider Clock { get; }
}

public sealed record AdapterCapabilities(
    bool SupportsTransactions,
    bool SupportsCancellation,
    bool SupportsReplaceView,
    bool SupportsTablePromotion,
    bool SupportsIncremental,
    bool SupportsSeed,
    bool SupportsSnapshot,
    bool SupportsLocks)
{
    public static AdapterCapabilities None { get; } = new(false, false, false, false, false, false, false, false);
}

public sealed record ProjectLoadRequest
{
    public ProjectLoadRequest(string projectRoot, string? target = null)
    {
        ProjectRoot = string.IsNullOrWhiteSpace(projectRoot)
            ? throw new ArgumentException("A project root is required.", nameof(projectRoot))
            : projectRoot;
        Target = target;
    }

    public string ProjectRoot { get; }
    public string? Target { get; }
}

public sealed record ProjectDefinition
{
    public ProjectDefinition(string name, ImmutableArray<NodeId> nodes)
    {
        Name = Identifier.Require(name);
        Nodes = nodes;
    }

    public string Name { get; }
    public ImmutableArray<NodeId> Nodes { get; }
}

public sealed record CompilationRequest
{
    public CompilationRequest(ProjectDefinition project, string target)
    {
        Project = project ?? throw new ArgumentNullException(nameof(project));
        Target = Identifier.Require(target);
    }

    public ProjectDefinition Project { get; }
    public string Target { get; }
}

public sealed record CompiledNode
{
    public CompiledNode(
        NodeId id,
        string sql,
        ImmutableArray<NodeId> dependencies,
        string? path = null,
        ImmutableHashSet<string>? tags = null,
        RequiredAdapterCapabilities requiredCapabilities = RequiredAdapterCapabilities.None)
    {
        Id = id ?? throw new ArgumentNullException(nameof(id));
        Sql = string.IsNullOrWhiteSpace(sql) ? throw new ArgumentException("Compiled SQL is required.", nameof(sql)) : sql;
        Dependencies = dependencies;
        Path = NormalizePath(path ?? $"nodes/{id.Name}.sql");
        Tags = (tags ?? ImmutableHashSet<string>.Empty)
            .Select(Identifier.Require)
            .ToImmutableHashSet(StringComparer.OrdinalIgnoreCase);
        RequiredCapabilities = requiredCapabilities;
    }

    public NodeId Id { get; }
    public string Sql { get; }
    public ImmutableArray<NodeId> Dependencies { get; }
    public string Path { get; }
    public ImmutableHashSet<string> Tags { get; }
    public RequiredAdapterCapabilities RequiredCapabilities { get; }

    private static string NormalizePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || System.IO.Path.IsPathRooted(path))
            throw new ArgumentException("Node paths must be relative.", nameof(path));

        var normalized = path.Replace('\\', '/');
        if (normalized.Split('/').Any(static segment => segment is "" or "." or ".."))
            throw new ArgumentException("Node paths cannot contain empty, current, or parent segments.", nameof(path));

        return normalized;
    }
}

public sealed record SelectionRequest
{
    public SelectionRequest(
        ImmutableArray<string> select,
        ImmutableArray<string> exclude,
        DependencySelectionPolicy dependencyPolicy = DependencySelectionPolicy.IncludeTransitive)
    {
        Select = ValidateSelectors(select, nameof(select));
        Exclude = ValidateSelectors(exclude, nameof(exclude));
        DependencyPolicy = dependencyPolicy;
    }

    public ImmutableArray<string> Select { get; }
    public ImmutableArray<string> Exclude { get; }
    public DependencySelectionPolicy DependencyPolicy { get; }

    private static ImmutableArray<string> ValidateSelectors(ImmutableArray<string> selectors, string parameterName)
    {
        foreach (var selector in selectors)
        {
            if (string.IsNullOrWhiteSpace(selector))
                throw new ArgumentException("Selectors cannot be empty.", parameterName);
        }

        return selectors;
    }
}

public sealed record GraphDefinition(
    ImmutableArray<CompiledNode> Nodes,
    ImmutableDictionary<NodeId, ImmutableArray<NodeId>> Parents,
    ImmutableDictionary<NodeId, ImmutableArray<NodeId>> Children);
public sealed record ExecutionPlan(ImmutableArray<CompiledNode> Nodes, AdapterCapabilities Capabilities)
{
    public ImmutableDictionary<NodeId, ImmutableArray<NodeId>> Parents { get; init; } =
        ImmutableDictionary<NodeId, ImmutableArray<NodeId>>.Empty;

    public ImmutableDictionary<NodeId, ImmutableArray<NodeId>> Children { get; init; } =
        ImmutableDictionary<NodeId, ImmutableArray<NodeId>>.Empty;

    public ImmutableArray<string> AppliedSelectors { get; init; } = ImmutableArray<string>.Empty;
}
public sealed record ArtifactDocument(string Name, string Json);
public sealed record StateRelation(string Schema, string Name)
{
    public Relation ToRelation() => new(Identifier.Require(Schema), Identifier.Require(Name));
}
public sealed record StateSnapshot(string Version, ImmutableArray<NodeId> Nodes, ImmutableDictionary<string, string>? Hashes = null, ImmutableDictionary<string, StateRelation>? Relations = null);
public sealed record RunResult(Guid RunId, ImmutableArray<NodeResult> Nodes, bool IsCancelled);
