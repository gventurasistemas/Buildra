using System.Collections.Immutable;

namespace DataBuildra.Jinja;

/// <summary>Controls the delimiters accepted by the generic Jinja language.</summary>
public sealed record JinjaSyntax
{
    public JinjaSyntax(
        string variableStart = "{{",
        string variableEnd = "}}",
        string statementStart = "{%",
        string statementEnd = "%}",
        string commentStart = "{#",
        string commentEnd = "#}")
    {
        var delimiters = new[] { variableStart, variableEnd, statementStart, statementEnd, commentStart, commentEnd };
        if (delimiters.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException("Jinja delimiters cannot be empty or whitespace.", nameof(variableStart));
        }

        if (delimiters.Distinct(StringComparer.Ordinal).Count() != delimiters.Length)
        {
            throw new ArgumentException("Jinja delimiters must be distinct.", nameof(variableStart));
        }

        VariableStart = variableStart;
        VariableEnd = variableEnd;
        StatementStart = statementStart;
        StatementEnd = statementEnd;
        CommentStart = commentStart;
        CommentEnd = commentEnd;
    }

    public string VariableStart { get; }
    public string VariableEnd { get; }
    public string StatementStart { get; }
    public string StatementEnd { get; }
    public string CommentStart { get; }
    public string CommentEnd { get; }
}

/// <summary>Hard limits applied by compilation and execution stages.</summary>
public sealed record JinjaExecutionLimits
{
    public JinjaExecutionLimits(
        int maxInstructions = 100_000,
        int maxCallDepth = 64,
        int maxTemplateDepth = 32,
        int maxOutputCharacters = 4_000_000,
        int maxSourceCharacters = 2_000_000,
        TimeSpan maxExecutionTime = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxInstructions, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxCallDepth, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxTemplateDepth, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxOutputCharacters, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxSourceCharacters, 1);
        if (maxExecutionTime == default) maxExecutionTime = TimeSpan.FromSeconds(30);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxExecutionTime, TimeSpan.Zero);
        MaxInstructions = maxInstructions;
        MaxCallDepth = maxCallDepth;
        MaxTemplateDepth = maxTemplateDepth;
        MaxOutputCharacters = maxOutputCharacters;
        MaxSourceCharacters = maxSourceCharacters;
        MaxExecutionTime = maxExecutionTime;
    }

    public int MaxInstructions { get; }
    public int MaxCallDepth { get; }
    public int MaxTemplateDepth { get; }
    public int MaxOutputCharacters { get; }
    public int MaxSourceCharacters { get; }
    public TimeSpan MaxExecutionTime { get; }
}

/// <summary>Construction options for an isolated generic Jinja environment.</summary>
public sealed record JinjaEnvironmentOptions
{
    public JinjaEnvironmentOptions(JinjaSyntax? syntax = null, JinjaExecutionLimits? limits = null)
    {
        Syntax = syntax ?? new JinjaSyntax();
        Limits = limits ?? new JinjaExecutionLimits();
    }

    public JinjaSyntax Syntax { get; }
    public JinjaExecutionLimits Limits { get; }
}

/// <summary>Classifies extension points without coupling generic Jinja to dbt or SQL.</summary>
public enum JinjaExtensionKind
{
    Filter,
    Function,
    Test
}

/// <summary>Names an extension that a later execution phase may bind to a safe callable.</summary>
public sealed record JinjaExtensionDescriptor
{
    public JinjaExtensionDescriptor(string name, JinjaExtensionKind kind)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("An extension name is required.", nameof(name));
        }

        if (!name.All(character => char.IsLetterOrDigit(character) || character is '_' or '-'))
        {
            throw new ArgumentException("Extension names may contain only letters, digits, '_' and '-'.", nameof(name));
        }

        Name = name;
        Kind = kind;
    }

    public string Name { get; }
    public JinjaExtensionKind Kind { get; }
}

/// <summary>Identifies an exact source span for diagnostics without referencing product compiler types.</summary>
public sealed record JinjaSourceSpan
{
    public JinjaSourceSpan(string sourceName, int offset, int line, int column, int length = 0)
    {
        if (string.IsNullOrWhiteSpace(sourceName)) throw new ArgumentException("A source name is required.", nameof(sourceName));
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfLessThan(line, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(column, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        SourceName = sourceName;
        Offset = offset;
        Line = line;
        Column = column;
        Length = length;
    }

    public string SourceName { get; }
    public int Offset { get; }
    public int Line { get; }
    public int Column { get; }
    public int Length { get; }
}

public enum JinjaDiagnosticSeverity
{
    Error,
    Warning
}

/// <summary>Structured, serializable diagnostic contract for subsequent language stages.</summary>
public sealed record JinjaDiagnostic
{
    public JinjaDiagnostic(string code, string message, JinjaDiagnosticSeverity severity, JinjaSourceSpan? span = null)
    {
        if (string.IsNullOrWhiteSpace(code)) throw new ArgumentException("A diagnostic code is required.", nameof(code));
        if (string.IsNullOrWhiteSpace(message)) throw new ArgumentException("A diagnostic message is required.", nameof(message));
        Code = code;
        Message = message;
        Severity = severity;
        Span = span;
    }

    public string Code { get; }
    public string Message { get; }
    public JinjaDiagnosticSeverity Severity { get; }
    public JinjaSourceSpan? Span { get; }
}

/// <summary>Source supplied by a restricted template loader in the multiple-template stage.</summary>
public sealed record JinjaTemplateSource
{
    public JinjaTemplateSource(string name, string content)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("A template name is required.", nameof(name));
        ArgumentNullException.ThrowIfNull(content);
        Name = name;
        Content = content;
    }

    public string Name { get; }
    public string Content { get; }
}

/// <summary>Future-safe loader boundary; implementations must enforce their own path allowlist.</summary>
public interface IJinjaTemplateLoader
{
    ValueTask<JinjaTemplateSource?> TryLoadAsync(string name, CancellationToken cancellationToken);
}

/// <summary>
/// Immutable configuration and extension registry for the generic language. Rendering is deliberately
/// absent until lexer, parser, compiler and VM stages have supplied executable semantics.
/// </summary>
public sealed class JinjaEnvironment
{
    private readonly ImmutableArray<JinjaExtensionDescriptor> extensions;

    private JinjaEnvironment(JinjaEnvironmentOptions options, ImmutableArray<JinjaExtensionDescriptor> extensions)
    {
        Options = options;
        this.extensions = extensions;
    }

    public JinjaEnvironmentOptions Options { get; }
    public IReadOnlyList<JinjaExtensionDescriptor> Extensions => extensions;

    public static JinjaEnvironment Create(JinjaEnvironmentOptions? options = null) =>
        new(options ?? new JinjaEnvironmentOptions(), ImmutableArray<JinjaExtensionDescriptor>.Empty);

    public JinjaEnvironment WithExtension(JinjaExtensionDescriptor extension)
    {
        ArgumentNullException.ThrowIfNull(extension);
        if (extensions.Any(existing => string.Equals(existing.Name, extension.Name, StringComparison.Ordinal)))
        {
            throw new ArgumentException($"An extension named '{extension.Name}' is already registered.", nameof(extension));
        }

        return new JinjaEnvironment(Options, extensions.Add(extension));
    }
}
