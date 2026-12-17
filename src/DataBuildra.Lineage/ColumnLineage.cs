using System.Collections.Immutable;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace DataBuildra.Lineage;

public enum SqlDialect
{
    SqlServer,
    PostgreSql,
    DuckDb,
}

public enum LineageConfidence
{
    Exact,
    Derived,
    Unknown,
}

public sealed record LineageRelationSchema
{
    public LineageRelationSchema(string relation, IEnumerable<string> columns)
    {
        Relation = string.IsNullOrWhiteSpace(relation) ? throw new ArgumentException("A relation is required.", nameof(relation)) : relation;
        ArgumentNullException.ThrowIfNull(columns);
        Columns = columns.Select(RequireColumn).Distinct(StringComparer.OrdinalIgnoreCase).ToImmutableArray();
    }

    public string Relation { get; }
    public ImmutableArray<string> Columns { get; }

    private static string RequireColumn(string column) => string.IsNullOrWhiteSpace(column)
        ? throw new ArgumentException("Catalog columns cannot be empty.", nameof(column))
        : column;
}

public sealed record ColumnLineageSource(string Relation, string Column);

public sealed record ColumnLineageFinding(
    string TargetColumn,
    ImmutableArray<ColumnLineageSource> Sources,
    LineageConfidence Confidence,
    string? Reason = null);

public sealed record ColumnLineageResult(
    string TargetRelation,
    ImmutableArray<ColumnLineageFinding> Columns,
    ImmutableArray<string> Diagnostics);

public static class ColumnLineageAnalyzer
{
    private const int MaxSqlLength = 1_048_576;
    private const int MaxCacheEntries = 256;
    private static readonly ConcurrentDictionary<string, ColumnLineageResult> Cache = new(StringComparer.Ordinal);

    public static ColumnLineageResult Analyze(
        string targetRelation,
        string sql,
        SqlDialect dialect,
        IEnumerable<LineageRelationSchema> catalog)
    {
        if (string.IsNullOrWhiteSpace(targetRelation)) throw new ArgumentException("A target relation is required.", nameof(targetRelation));
        if (string.IsNullOrWhiteSpace(sql)) throw new ArgumentException("SQL is required.", nameof(sql));
        if (sql.Length > MaxSqlLength) return Unknown(targetRelation, "SQL exceeds the 1 MiB analysis limit.");
        ArgumentNullException.ThrowIfNull(catalog);
        var catalogArray = catalog.ToArray();
        var cacheKey = CacheKey(targetRelation, sql, dialect, catalogArray);
        if (Cache.TryGetValue(cacheKey, out var cached)) return cached;
        var result = AnalyzeUncached(targetRelation, sql, dialect, catalogArray);
        if (Cache.Count >= MaxCacheEntries) Cache.TryRemove(Cache.Keys.FirstOrDefault() ?? cacheKey, out _);
        Cache.TryAdd(cacheKey, result);
        return result;
    }

    private static ColumnLineageResult AnalyzeUncached(string targetRelation, string sql, SqlDialect dialect, IEnumerable<LineageRelationSchema> catalog)
    {

        try
        {
            var schemas = new Dictionary<string, LineageRelationSchema>(StringComparer.OrdinalIgnoreCase);
            foreach (var schema in catalog)
            {
                ArgumentNullException.ThrowIfNull(schema);
                if (!schemas.TryAdd(NormalizeRelation(schema.Relation), schema))
                    return Unknown(targetRelation, $"Catalog relation '{schema.Relation}' is duplicated.");
            }

            var query = new SqlParser(SqlLexer.Tokenize(sql, dialect)).Parse();
            return ResolveQuery(targetRelation, query, schemas, new Dictionary<string, ResolvedRelation>(StringComparer.OrdinalIgnoreCase));
        }
        catch (LineageParseException exception)
        {
            return Unknown(targetRelation, exception.Message);
        }
    }

    private static string CacheKey(string targetRelation, string sql, SqlDialect dialect, IReadOnlyList<LineageRelationSchema> catalog)
    {
        var material = string.Join('\u001f', targetRelation, dialect, sql, string.Join('\u001e', catalog.OrderBy(item => item.Relation, StringComparer.OrdinalIgnoreCase).Select(item => $"{item.Relation}:{string.Join(',', item.Columns)}")));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(material)));
    }

    private static ColumnLineageResult ResolveQuery(
        string targetRelation,
        QueryAst query,
        IReadOnlyDictionary<string, LineageRelationSchema> catalog,
        IReadOnlyDictionary<string, ResolvedRelation> inheritedCtes)
    {
        var ctes = new Dictionary<string, ResolvedRelation>(inheritedCtes, StringComparer.OrdinalIgnoreCase);
        foreach (var cte in query.Ctes)
        {
            var result = ResolveQuery(cte.Name, cte.Query, catalog, ctes);
            ctes[cte.Name] = ResolvedRelation.FromCte(cte.Name, result.Columns);
        }

        var bindings = query.Sources.Select(source => Bind(source, catalog, ctes)).ToArray();
        var findings = new List<ColumnLineageFinding>();
        var ordinal = 0;
        foreach (var projection in query.Projections)
        {
            ordinal++;
            findings.AddRange(ResolveProjection(projection, bindings, ordinal));
        }

        var normalized = findings
            .GroupBy(item => item.TargetColumn, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.Count() == 1
                ? group.Single()
                : UnknownFinding(group.Key, $"Output column '{group.Key}' is produced more than once."))
            .ToImmutableArray();
        var diagnostics = normalized
            .Where(item => item.Confidence == LineageConfidence.Unknown)
            .Select(item => $"DBL3401: {item.TargetColumn}: {item.Reason}")
            .ToImmutableArray();
        return new ColumnLineageResult(targetRelation, normalized, diagnostics);
    }

    private static ResolvedRelation Bind(
        SourceAst source,
        IReadOnlyDictionary<string, LineageRelationSchema> catalog,
        IReadOnlyDictionary<string, ResolvedRelation> ctes)
    {
        if (ctes.TryGetValue(source.Relation, out var cte)) return cte with { Alias = source.Alias };
        if (!catalog.TryGetValue(NormalizeRelation(source.Relation), out var schema))
            return ResolvedRelation.Unknown(source.Relation, source.Alias);

        var columns = schema.Columns.ToDictionary(
            column => column,
            column => new ColumnLineageFinding(
                column,
                [new ColumnLineageSource(schema.Relation, column)],
                LineageConfidence.Exact),
            StringComparer.OrdinalIgnoreCase);
        return new ResolvedRelation(schema.Relation, source.Alias, columns.ToImmutableDictionary(StringComparer.OrdinalIgnoreCase), false);
    }

    private static ColumnLineageFinding[] ResolveProjection(
        ProjectionAst projection,
        IReadOnlyList<ResolvedRelation> bindings,
        int ordinal)
    {
        var (expression, alias) = SplitAlias(projection.Tokens);
        if (TryReadStar(expression, out var qualifier)) return ExpandStar(qualifier, bindings);

        var references = ReadColumnReferences(expression);
        var target = alias ?? (TryReadDirectReference(expression, out var direct) ? direct.Column : $"<expression:{ordinal}>");
        if (references.Count == 0)
        {
            if (expression.Any(token => token.Kind == SqlTokenKind.Star))
                return [UnknownFinding(target, "Star inside an expression has no resolvable source column.")];
            return [new ColumnLineageFinding(target, [], LineageConfidence.Derived, "Expression has no input columns.")];
        }

        var resolved = references.Select(reference => ResolveReference(reference, bindings)).ToArray();
        var unresolved = resolved.FirstOrDefault(item => item.Confidence == LineageConfidence.Unknown);
        if (unresolved is not null)
            return [UnknownFinding(target, unresolved.Reason ?? "Column reference could not be resolved.")];

        var sources = resolved
            .SelectMany(item => item.Sources)
            .DistinctBy(item => $"{NormalizeRelation(item.Relation)}\u001f{item.Column}", StringComparer.OrdinalIgnoreCase)
            .ToImmutableArray();
        var isDirect = TryReadDirectReference(expression, out _);
        var confidence = isDirect && resolved.All(item => item.Confidence == LineageConfidence.Exact)
            ? LineageConfidence.Exact
            : LineageConfidence.Derived;
        return [new ColumnLineageFinding(target, sources, confidence)];
    }

    private static ColumnLineageFinding[] ExpandStar(
        string? qualifier,
        IReadOnlyList<ResolvedRelation> bindings)
    {
        if (qualifier is not null)
        {
            var matches = bindings.Where(binding => Matches(binding, qualifier)).ToArray();
            if (matches.Length != 1)
                return [UnknownFinding($"{qualifier}.*", matches.Length == 0 ? $"Qualifier '{qualifier}' was not found." : $"Qualifier '{qualifier}' is ambiguous.")];
            if (matches[0].UnknownSchema)
                return [UnknownFinding($"{qualifier}.*", $"Catalog is unavailable for relation '{matches[0].Relation}'.")];
            return matches[0].Columns.Values.Select(PropagateStar).ToArray();
        }

        if (bindings.Count == 0) return [UnknownFinding("*", "Star has no input relation.")];
        if (bindings.Any(binding => binding.UnknownSchema)) return [UnknownFinding("*", "Catalog is required to expand every input relation.")];
        return bindings
            .SelectMany(binding => binding.Columns.Values)
            .GroupBy(item => item.TargetColumn, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.Count() == 1
                ? PropagateStar(group.Single())
                : UnknownFinding(group.Key, $"Star expansion produces ambiguous output column '{group.Key}'."))
            .ToArray();
    }

    private static ColumnLineageFinding PropagateStar(ColumnLineageFinding source) =>
        source.Confidence == LineageConfidence.Unknown
            ? UnknownFinding(source.TargetColumn, source.Reason ?? "Star source is unknown.")
            : new ColumnLineageFinding(source.TargetColumn, source.Sources, source.Confidence);

    private static ColumnLineageFinding ResolveReference(
        ColumnReference reference,
        IReadOnlyList<ResolvedRelation> bindings)
    {
        if (reference.Qualifier is not null)
        {
            var matches = bindings.Where(binding => Matches(binding, reference.Qualifier)).ToArray();
            if (matches.Length == 0) return UnknownFinding(reference.Column, $"Qualifier '{reference.Qualifier}' was not found.");
            if (matches.Length > 1) return UnknownFinding(reference.Column, $"Qualifier '{reference.Qualifier}' is ambiguous.");
            return ResolveFromBinding(reference.Column, matches[0]);
        }

        if (bindings.Any(binding => binding.UnknownSchema))
            return UnknownFinding(reference.Column, $"Column '{reference.Column}' cannot be resolved while an input catalog is unavailable.");
        var candidates = bindings.Where(binding => binding.Columns.ContainsKey(reference.Column)).ToArray();
        return candidates.Length switch
        {
            0 => UnknownFinding(reference.Column, $"Column '{reference.Column}' was not found in the input catalog."),
            1 => ResolveFromBinding(reference.Column, candidates[0]),
            _ => UnknownFinding(reference.Column, $"Column '{reference.Column}' is ambiguous across input relations."),
        };
    }

    private static ColumnLineageFinding ResolveFromBinding(string column, ResolvedRelation binding)
    {
        if (binding.UnknownSchema)
            return UnknownFinding(column, $"Catalog is unavailable for relation '{binding.Relation}'.");
        return binding.Columns.TryGetValue(column, out var finding)
            ? finding
            : UnknownFinding(column, $"Column '{column}' was not found in relation '{binding.Relation}'.");
    }

    private static bool Matches(ResolvedRelation binding, string qualifier)
    {
        if (string.Equals(binding.Alias, qualifier, StringComparison.OrdinalIgnoreCase)) return true;
        if (string.Equals(binding.Relation, qualifier, StringComparison.OrdinalIgnoreCase)) return true;
        var last = binding.Relation.Split('.').Last();
        return string.Equals(last, qualifier, StringComparison.OrdinalIgnoreCase);
    }

    private static (IReadOnlyList<SqlToken> Expression, string? Alias) SplitAlias(IReadOnlyList<SqlToken> tokens)
    {
        var depth = 0;
        for (var index = tokens.Count - 1; index >= 0; index--)
        {
            depth += tokens[index].Kind switch { SqlTokenKind.CloseParen => 1, SqlTokenKind.OpenParen => -1, _ => 0 };
            if (depth == 0 && tokens[index].Is("AS") && index + 2 == tokens.Count && tokens[index + 1].Kind == SqlTokenKind.Identifier)
                return (tokens.Take(index).ToArray(), tokens[index + 1].Text);
        }

        if (tokens.Count >= 2 && tokens[^1].Kind == SqlTokenKind.Identifier)
        {
            var previous = tokens[^2];
            if (previous.Kind is SqlTokenKind.Identifier or SqlTokenKind.CloseParen)
                return (tokens.Take(tokens.Count - 1).ToArray(), tokens[^1].Text);
        }
        return (tokens, null);
    }

    private static bool TryReadStar(IReadOnlyList<SqlToken> tokens, out string? qualifier)
    {
        qualifier = null;
        if (tokens.Count == 1 && tokens[0].Kind == SqlTokenKind.Star) return true;
        if (tokens.Count == 3 && tokens[0].Kind == SqlTokenKind.Identifier && tokens[1].Kind == SqlTokenKind.Dot && tokens[2].Kind == SqlTokenKind.Star)
        {
            qualifier = tokens[0].Text;
            return true;
        }
        return false;
    }

    private static bool TryReadDirectReference(IReadOnlyList<SqlToken> tokens, out ColumnReference reference)
    {
        if (tokens.Count == 1 && tokens[0].Kind == SqlTokenKind.Identifier && !SqlKeywords.Contains(tokens[0].Text))
        {
            reference = new ColumnReference(null, tokens[0].Text);
            return true;
        }
        if (tokens.Count == 3 && tokens[0].Kind == SqlTokenKind.Identifier && tokens[1].Kind == SqlTokenKind.Dot && tokens[2].Kind == SqlTokenKind.Identifier)
        {
            reference = new ColumnReference(tokens[0].Text, tokens[2].Text);
            return true;
        }
        reference = default;
        return false;
    }

    private static List<ColumnReference> ReadColumnReferences(IReadOnlyList<SqlToken> tokens)
    {
        var references = new List<ColumnReference>();
        for (var index = 0; index < tokens.Count; index++)
        {
            var token = tokens[index];
            if (token.Kind != SqlTokenKind.Identifier || SqlKeywords.Contains(token.Text)) continue;
            if (index + 1 < tokens.Count && tokens[index + 1].Kind == SqlTokenKind.OpenParen) continue;
            if (index + 4 < tokens.Count && tokens[index + 1].Kind == SqlTokenKind.Dot && tokens[index + 2].Kind == SqlTokenKind.Identifier && tokens[index + 3].Kind == SqlTokenKind.Dot && tokens[index + 4].Kind == SqlTokenKind.Identifier)
            {
                references.Add(new ColumnReference(tokens[index + 2].Text, tokens[index + 4].Text));
                index += 4;
                continue;
            }
            if (index + 2 < tokens.Count && tokens[index + 1].Kind == SqlTokenKind.Dot && tokens[index + 2].Kind == SqlTokenKind.Identifier)
            {
                references.Add(new ColumnReference(token.Text, tokens[index + 2].Text));
                index += 2;
                continue;
            }
            references.Add(new ColumnReference(null, token.Text));
        }
        return references;
    }

    private static ColumnLineageFinding UnknownFinding(string target, string reason) =>
        new(target, [], LineageConfidence.Unknown, reason);

    private static ColumnLineageResult Unknown(string targetRelation, string reason) =>
        new(targetRelation, [UnknownFinding("<statement>", reason)], [$"DBL3400: {reason}"]);

    private static string NormalizeRelation(string relation) => string.Join('.', relation.Split('.').Select(part => part.Trim()).Where(part => part.Length > 0));

    private static readonly HashSet<string> SqlKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "ALL", "AND", "AS", "ASC", "BETWEEN", "BY", "CASE", "CAST", "COLLATE", "CURRENT_DATE", "CURRENT_TIMESTAMP",
        "DESC", "DISTINCT", "ELSE", "END", "FALSE", "FILTER", "FROM", "GROUP", "HAVING", "IN", "IS", "LIKE",
        "NOT", "NULL", "ON", "OR", "ORDER", "OVER", "PARTITION", "QUALIFY", "SELECT", "THEN", "TRUE", "WHEN", "WHERE",
    };

    private readonly record struct ColumnReference(string? Qualifier, string Column);

    private sealed record ResolvedRelation(
        string Relation,
        string Alias,
        ImmutableDictionary<string, ColumnLineageFinding> Columns,
        bool UnknownSchema)
    {
        public static ResolvedRelation Unknown(string relation, string alias) =>
            new(relation, alias, ImmutableDictionary.Create<string, ColumnLineageFinding>(StringComparer.OrdinalIgnoreCase), true);

        public static ResolvedRelation FromCte(string name, IEnumerable<ColumnLineageFinding> columns) =>
            new(name, name, columns.ToImmutableDictionary(item => item.TargetColumn, StringComparer.OrdinalIgnoreCase), false);
    }
}

internal enum SqlTokenKind
{
    Identifier,
    String,
    Number,
    Dot,
    Comma,
    Star,
    OpenParen,
    CloseParen,
    Operator,
    Semicolon,
    End,
}

internal readonly record struct SqlToken(SqlTokenKind Kind, string Text)
{
    public bool Is(string value) => Kind == SqlTokenKind.Identifier && string.Equals(Text, value, StringComparison.OrdinalIgnoreCase);
}

internal static class SqlLexer
{
    public static IReadOnlyList<SqlToken> Tokenize(string sql, SqlDialect dialect)
    {
        var tokens = new List<SqlToken>();
        for (var index = 0; index < sql.Length;)
        {
            var current = sql[index];
            if (char.IsWhiteSpace(current)) { index++; continue; }
            if (current == '-' && index + 1 < sql.Length && sql[index + 1] == '-') { index = SkipLineComment(sql, index + 2); continue; }
            if (current == '/' && index + 1 < sql.Length && sql[index + 1] == '*') { index = SkipBlockComment(sql, index + 2); continue; }
            if (current == '[' && dialect == SqlDialect.SqlServer) { tokens.Add(ReadDelimited(sql, ref index, '[', ']', "]]")); continue; }
            if (current == '"') { tokens.Add(ReadDelimited(sql, ref index, '"', '"', "\"\"")); continue; }
            if (current == '\'') { tokens.Add(ReadString(sql, ref index)); continue; }
            if (char.IsLetter(current) || current is '_' or '$' or '#') { tokens.Add(ReadIdentifier(sql, ref index)); continue; }
            if (char.IsDigit(current)) { tokens.Add(ReadNumber(sql, ref index)); continue; }
            tokens.Add(current switch
            {
                '.' => new SqlToken(SqlTokenKind.Dot, "."),
                ',' => new SqlToken(SqlTokenKind.Comma, ","),
                '*' => new SqlToken(SqlTokenKind.Star, "*"),
                '(' => new SqlToken(SqlTokenKind.OpenParen, "("),
                ')' => new SqlToken(SqlTokenKind.CloseParen, ")"),
                ';' => new SqlToken(SqlTokenKind.Semicolon, ";"),
                _ => new SqlToken(SqlTokenKind.Operator, current.ToString()),
            });
            index++;
        }
        tokens.Add(new SqlToken(SqlTokenKind.End, string.Empty));
        return tokens;
    }

    private static int SkipLineComment(string sql, int index)
    {
        while (index < sql.Length && sql[index] is not '\r' and not '\n') index++;
        return index;
    }

    private static int SkipBlockComment(string sql, int index)
    {
        while (index + 1 < sql.Length && (sql[index] != '*' || sql[index + 1] != '/')) index++;
        if (index + 1 >= sql.Length) throw new LineageParseException("Unterminated SQL block comment.");
        return index + 2;
    }

    private static SqlToken ReadDelimited(string sql, ref int index, char start, char end, string escapedEnd)
    {
        index++;
        var value = new System.Text.StringBuilder();
        while (index < sql.Length)
        {
            if (sql[index] == end)
            {
                if (index + 1 < sql.Length && sql.AsSpan(index, 2).SequenceEqual(escapedEnd))
                {
                    value.Append(end); index += 2; continue;
                }
                index++;
                return new SqlToken(SqlTokenKind.Identifier, value.ToString());
            }
            value.Append(sql[index++]);
        }
        throw new LineageParseException($"Unterminated identifier starting with '{start}'.");
    }

    private static SqlToken ReadString(string sql, ref int index)
    {
        index++;
        while (index < sql.Length)
        {
            if (sql[index] != '\'') { index++; continue; }
            if (index + 1 < sql.Length && sql[index + 1] == '\'') { index += 2; continue; }
            index++;
            return new SqlToken(SqlTokenKind.String, "<literal>");
        }
        throw new LineageParseException("Unterminated SQL string literal.");
    }

    private static SqlToken ReadIdentifier(string sql, ref int index)
    {
        var start = index++;
        while (index < sql.Length && (char.IsLetterOrDigit(sql[index]) || sql[index] is '_' or '$' or '#')) index++;
        return new SqlToken(SqlTokenKind.Identifier, sql[start..index]);
    }

    private static SqlToken ReadNumber(string sql, ref int index)
    {
        var start = index++;
        while (index < sql.Length && (char.IsDigit(sql[index]) || sql[index] == '.')) index++;
        return new SqlToken(SqlTokenKind.Number, sql[start..index]);
    }
}

internal sealed class SqlParser(IReadOnlyList<SqlToken> tokens)
{
    private const int MaxProjections = 256;
    private const int MaxSources = 64;
    private const int MaxCtes = 32;
    private int _position;

    public QueryAst Parse()
    {
        var query = ParseQuery();
        while (Match(SqlTokenKind.Semicolon)) { }
        if (Current.Kind != SqlTokenKind.End) throw Error($"Unsupported token '{Current.Text}' after SELECT.");
        return query;
    }

    private QueryAst ParseQuery()
    {
        var ctes = new List<CteAst>();
        if (Match("WITH"))
        {
            if (Match("RECURSIVE")) throw Error("Recursive CTEs are not supported for column lineage.");
            do
            {
                if (ctes.Count >= MaxCtes) throw Error($"CTE count exceeds the limit of {MaxCtes}.");
                var name = ExpectIdentifier("CTE name");
                if (Current.Kind == SqlTokenKind.OpenParen) throw Error("CTE column lists are not supported.");
                Expect("AS");
                Expect(SqlTokenKind.OpenParen, "'(' after CTE AS");
                var query = ParseQuery();
                Expect(SqlTokenKind.CloseParen, "')' after CTE query");
                ctes.Add(new CteAst(name, query));
            } while (Match(SqlTokenKind.Comma));
        }

        Expect("SELECT");
        Match("DISTINCT");
        if (Current.Is("TOP")) throw Error("SELECT TOP is outside the column-lineage subset.");
        var projections = ParseProjections();
        Expect("FROM");
        var sources = ParseSources();
        return new QueryAst(ctes, projections, sources);
    }

    private List<ProjectionAst> ParseProjections()
    {
        var projections = new List<ProjectionAst>();
        var current = new List<SqlToken>();
        var depth = 0;
        while (Current.Kind != SqlTokenKind.End)
        {
            if (depth == 0 && Current.Is("FROM")) break;
            if (depth == 0 && Current.Kind == SqlTokenKind.Comma)
            {
                AddProjection(projections, current); current = []; _position++; continue;
            }
            if (Current.Kind == SqlTokenKind.OpenParen) depth++;
            else if (Current.Kind == SqlTokenKind.CloseParen)
            {
                if (depth == 0) throw Error("SELECT is missing FROM.");
                depth--;
            }
            current.Add(Current); _position++;
        }
        AddProjection(projections, current);
        if (projections.Count > MaxProjections) throw Error($"Projection count exceeds the limit of {MaxProjections}.");
        return projections;
    }

    private static void AddProjection(List<ProjectionAst> projections, List<SqlToken> projection)
    {
        if (projection.Count == 0) throw new LineageParseException("SELECT contains an empty projection.");
        projections.Add(new ProjectionAst(projection));
    }

    private List<SourceAst> ParseSources()
    {
        var sources = new List<SourceAst> { ParseSource() };
        while (Current.Kind is not (SqlTokenKind.End or SqlTokenKind.CloseParen or SqlTokenKind.Semicolon))
        {
            if (Current.Is("UNION") || Current.Is("EXCEPT") || Current.Is("INTERSECT"))
                throw Error("Set operations are outside the column-lineage subset.");
            if (IsClauseBoundary(Current)) { SkipRemainderOfSelect(); break; }
            if (Match(SqlTokenKind.Comma)) { sources.Add(ParseSource()); continue; }
            if (TryConsumeJoin())
            {
                sources.Add(ParseSource());
                if (Match("ON")) SkipJoinPredicate();
                continue;
            }
            throw Error($"Unsupported FROM token '{Current.Text}'.");
        }
        if (sources.Count > MaxSources) throw Error($"Source count exceeds the limit of {MaxSources}.");
        return sources;
    }

    private SourceAst ParseSource()
    {
        if (Current.Kind == SqlTokenKind.OpenParen) throw Error("Subqueries in FROM are outside the column-lineage subset.");
        var parts = new List<string> { ExpectIdentifier("relation") };
        while (Match(SqlTokenKind.Dot)) parts.Add(ExpectIdentifier("qualified relation segment"));
        var relation = string.Join('.', parts);
        string alias;
        if (Match("AS")) alias = ExpectIdentifier("relation alias");
        else if (Current.Kind == SqlTokenKind.Identifier && !IsReservedAfterSource(Current)) alias = ExpectIdentifier("relation alias");
        else alias = parts[^1];
        return new SourceAst(relation, alias);
    }

    private bool TryConsumeJoin()
    {
        var saved = _position;
        while (Current.Is("INNER") || Current.Is("LEFT") || Current.Is("RIGHT") || Current.Is("FULL") || Current.Is("CROSS") || Current.Is("OUTER")) _position++;
        if (Match("JOIN")) return true;
        _position = saved;
        return false;
    }

    private void SkipJoinPredicate()
    {
        var depth = 0;
        while (Current.Kind is not (SqlTokenKind.End or SqlTokenKind.Semicolon))
        {
            if (depth == 0 && (Current.Kind == SqlTokenKind.CloseParen || IsClauseBoundary(Current) || IsJoinStart(Current))) return;
            if (Current.Kind == SqlTokenKind.OpenParen) depth++;
            else if (Current.Kind == SqlTokenKind.CloseParen) depth--;
            _position++;
        }
    }

    private void SkipRemainderOfSelect()
    {
        var depth = 0;
        while (Current.Kind is not (SqlTokenKind.End or SqlTokenKind.Semicolon))
        {
            if (depth == 0 && Current.Kind == SqlTokenKind.CloseParen) return;
            if (depth == 0 && (Current.Is("UNION") || Current.Is("EXCEPT") || Current.Is("INTERSECT")))
                throw Error("Set operations are outside the column-lineage subset.");
            if (Current.Kind == SqlTokenKind.OpenParen) depth++;
            else if (Current.Kind == SqlTokenKind.CloseParen) depth--;
            _position++;
        }
    }

    private static bool IsClauseBoundary(SqlToken token) => token.Is("WHERE") || token.Is("GROUP") || token.Is("HAVING") || token.Is("ORDER") || token.Is("LIMIT") || token.Is("OFFSET") || token.Is("FETCH") || token.Is("QUALIFY");
    private static bool IsJoinStart(SqlToken token) => token.Is("JOIN") || token.Is("INNER") || token.Is("LEFT") || token.Is("RIGHT") || token.Is("FULL") || token.Is("CROSS");
    private static bool IsReservedAfterSource(SqlToken token) => token.Is("ON") || IsJoinStart(token) || IsClauseBoundary(token) || token.Is("UNION") || token.Is("EXCEPT") || token.Is("INTERSECT");

    private string ExpectIdentifier(string description)
    {
        if (Current.Kind != SqlTokenKind.Identifier) throw Error($"Expected {description}.");
        return tokens[_position++].Text;
    }

    private void Expect(string keyword)
    {
        if (!Match(keyword)) throw Error($"Expected {keyword}.");
    }

    private void Expect(SqlTokenKind kind, string description)
    {
        if (!Match(kind)) throw Error($"Expected {description}.");
    }

    private bool Match(string keyword)
    {
        if (!Current.Is(keyword)) return false;
        _position++;
        return true;
    }

    private bool Match(SqlTokenKind kind)
    {
        if (Current.Kind != kind) return false;
        _position++;
        return true;
    }

    private SqlToken Current => tokens[_position];
    private LineageParseException Error(string message) => new($"{message} Token index {_position}.");
}

internal sealed record QueryAst(IReadOnlyList<CteAst> Ctes, IReadOnlyList<ProjectionAst> Projections, IReadOnlyList<SourceAst> Sources);
internal sealed record CteAst(string Name, QueryAst Query);
internal sealed record ProjectionAst(IReadOnlyList<SqlToken> Tokens);
internal sealed record SourceAst(string Relation, string Alias);
internal sealed class LineageParseException(string message) : Exception(message);
