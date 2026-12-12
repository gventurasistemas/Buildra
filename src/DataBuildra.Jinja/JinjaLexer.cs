using System.Collections.Immutable;

namespace DataBuildra.Jinja;

public enum JinjaTokenKind
{
    Text,
    VariableStart,
    VariableEnd,
    StatementStart,
    StatementEnd,
    Comment,
    Identifier,
    StringLiteral,
    IntegerLiteral,
    FloatLiteral,
    Operator,
    Punctuation,
    EndOfFile
}

/// <summary>Lexical unit with its exact original source position and whitespace-control flags.</summary>
public sealed record JinjaToken(
    JinjaTokenKind Kind,
    string Lexeme,
    JinjaSourceSpan Span,
    bool TrimLeft = false,
    bool TrimRight = false);

/// <summary>Non-throwing lexical result. Errors are diagnostics and never a successful token stream.</summary>
public sealed record JinjaLexResult(
    ImmutableArray<JinjaToken> Tokens,
    ImmutableArray<JinjaDiagnostic> Diagnostics)
{
    public bool Success => Diagnostics.All(diagnostic => diagnostic.Severity != JinjaDiagnosticSeverity.Error);
}

/// <summary>Tokenizes generic Jinja source without performing parsing, evaluation or I/O.</summary>
public static class JinjaLexer
{
    private const string InvalidCharacterCode = "JINJA1001";
    private const string UnclosedTagCode = "JINJA1002";
    private const string UnclosedStringCode = "JINJA1003";

    public static JinjaLexResult Tokenize(JinjaTemplateSource source, JinjaEnvironmentOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        var effectiveOptions = options ?? new JinjaEnvironmentOptions();
        var tokens = ImmutableArray.CreateBuilder<JinjaToken>();
        var diagnostics = ImmutableArray.CreateBuilder<JinjaDiagnostic>();
        var lineMap = new LineMap(source.Content);

        if (source.Content.Length > effectiveOptions.Limits.MaxSourceCharacters)
        {
            diagnostics.Add(Diagnostic("JINJA1000", "Template source size limit exceeded.", source, lineMap, 0, 0));
            tokens.Add(Token(JinjaTokenKind.EndOfFile, string.Empty, source, lineMap, source.Content.Length, 0));
            return new JinjaLexResult(tokens.ToImmutable(), diagnostics.ToImmutable());
        }

        var index = 0;
        var textStart = 0;
        while (index < source.Content.Length)
        {
            var marker = FindNextMarker(source.Content, index, effectiveOptions.Syntax);
            if (marker is null)
            {
                AddText(tokens, source, lineMap, textStart, source.Content.Length, trimTrailing: false);
                index = source.Content.Length;
                break;
            }

            AddText(tokens, source, lineMap, textStart, marker.Value.Offset, trimTrailing: false);
            index = marker.Value.Offset + marker.Value.Start.Length;
            var trimLeft = ConsumeTrimMarker(source.Content, ref index);
            if (trimLeft && tokens.Count > 0 && tokens[^1].Kind == JinjaTokenKind.Text)
            {
                var prior = tokens[^1];
                var trimmed = prior.Lexeme.TrimEnd();
                if (trimmed.Length == 0) tokens.RemoveAt(tokens.Count - 1);
                else tokens[^1] = prior with { Lexeme = trimmed };
            }

            if (marker.Value.Kind == MarkerKind.Comment)
            {
                index = LexComment(source, effectiveOptions.Syntax, lineMap, tokens, diagnostics, marker.Value.Offset, index, trimLeft);
                textStart = index;
                continue;
            }

            var startKind = marker.Value.Kind == MarkerKind.Variable ? JinjaTokenKind.VariableStart : JinjaTokenKind.StatementStart;
            tokens.Add(Token(startKind, marker.Value.Start, source, lineMap, marker.Value.Offset, marker.Value.Start.Length, trimLeft: trimLeft));
            index = LexTag(source, effectiveOptions.Syntax, lineMap, tokens, diagnostics, marker.Value.Kind, index);
            textStart = index;
        }

        tokens.Add(Token(JinjaTokenKind.EndOfFile, string.Empty, source, lineMap, source.Content.Length, 0));
        return new JinjaLexResult(tokens.ToImmutable(), diagnostics.ToImmutable());
    }

    private static int LexComment(
        JinjaTemplateSource source,
        JinjaSyntax syntax,
        LineMap lineMap,
        ImmutableArray<JinjaToken>.Builder tokens,
        ImmutableArray<JinjaDiagnostic>.Builder diagnostics,
        int markerOffset,
        int contentOffset,
        bool trimLeft)
    {
        var endOffset = source.Content.IndexOf(syntax.CommentEnd, contentOffset, StringComparison.Ordinal);
        if (endOffset < 0)
        {
            diagnostics.Add(Diagnostic(UnclosedTagCode, "Unclosed Jinja comment.", source, lineMap, markerOffset, syntax.CommentStart.Length));
            return source.Content.Length;
        }

        var trimRight = endOffset > contentOffset && source.Content[endOffset - 1] == '-';
        var contentEnd = trimRight ? endOffset - 1 : endOffset;
        tokens.Add(Token(JinjaTokenKind.Comment, source.Content[contentOffset..contentEnd], source, lineMap, markerOffset, endOffset + syntax.CommentEnd.Length - markerOffset, trimLeft, trimRight));
        var next = endOffset + syntax.CommentEnd.Length;
        return trimRight ? SkipWhitespace(source.Content, next) : next;
    }

    private static int LexTag(
        JinjaTemplateSource source,
        JinjaSyntax syntax,
        LineMap lineMap,
        ImmutableArray<JinjaToken>.Builder tokens,
        ImmutableArray<JinjaDiagnostic>.Builder diagnostics,
        MarkerKind markerKind,
        int contentOffset)
    {
        var end = markerKind == MarkerKind.Variable ? syntax.VariableEnd : syntax.StatementEnd;
        var endOffset = source.Content.IndexOf(end, contentOffset, StringComparison.Ordinal);
        if (endOffset < 0)
        {
            LexExpression(source, lineMap, tokens, diagnostics, contentOffset, source.Content.Length);
            diagnostics.Add(Diagnostic(UnclosedTagCode, "Unclosed Jinja tag.", source, lineMap, contentOffset, 0));
            return source.Content.Length;
        }

        var trimRight = endOffset > contentOffset && source.Content[endOffset - 1] == '-';
        var expressionEnd = trimRight ? endOffset - 1 : endOffset;
        LexExpression(source, lineMap, tokens, diagnostics, contentOffset, expressionEnd);
        var endKind = markerKind == MarkerKind.Variable ? JinjaTokenKind.VariableEnd : JinjaTokenKind.StatementEnd;
        var endTokenOffset = trimRight ? endOffset - 1 : endOffset;
        tokens.Add(Token(endKind, end, source, lineMap, endTokenOffset, end.Length, trimRight: trimRight));
        var next = endOffset + end.Length;
        return trimRight ? SkipWhitespace(source.Content, next) : next;
    }

    private static void LexExpression(
        JinjaTemplateSource source,
        LineMap lineMap,
        ImmutableArray<JinjaToken>.Builder tokens,
        ImmutableArray<JinjaDiagnostic>.Builder diagnostics,
        int start,
        int end)
    {
        var index = start;
        while (index < end)
        {
            var character = source.Content[index];
            if (char.IsWhiteSpace(character))
            {
                index++;
                continue;
            }

            if (IsIdentifierStart(character))
            {
                var tokenStart = index++;
                while (index < end && IsIdentifierPart(source.Content[index])) index++;
                tokens.Add(Token(JinjaTokenKind.Identifier, source.Content[tokenStart..index], source, lineMap, tokenStart, index - tokenStart));
                continue;
            }

            if (char.IsDigit(character))
            {
                var tokenStart = index++;
                while (index < end && char.IsDigit(source.Content[index])) index++;
                var kind = JinjaTokenKind.IntegerLiteral;
                if (index < end && source.Content[index] == '.' && index + 1 < end && char.IsDigit(source.Content[index + 1]))
                {
                    kind = JinjaTokenKind.FloatLiteral;
                    index++;
                    while (index < end && char.IsDigit(source.Content[index])) index++;
                }

                tokens.Add(Token(kind, source.Content[tokenStart..index], source, lineMap, tokenStart, index - tokenStart));
                continue;
            }

            if (character is '\'' or '"')
            {
                index = LexString(source, lineMap, tokens, diagnostics, index, end);
                continue;
            }

            var operatorLength = GetOperatorLength(source.Content, index, end);
            if (operatorLength > 0)
            {
                tokens.Add(Token(JinjaTokenKind.Operator, source.Content.Substring(index, operatorLength), source, lineMap, index, operatorLength));
                index += operatorLength;
                continue;
            }

            if (character is '(' or ')' or '[' or ']' or '{' or '}' or ',')
            {
                tokens.Add(Token(JinjaTokenKind.Punctuation, character.ToString(), source, lineMap, index, 1));
                index++;
                continue;
            }

            diagnostics.Add(Diagnostic(InvalidCharacterCode, $"Unexpected character '{character}'.", source, lineMap, index, 1));
            index++;
        }
    }

    private static int LexString(
        JinjaTemplateSource source,
        LineMap lineMap,
        ImmutableArray<JinjaToken>.Builder tokens,
        ImmutableArray<JinjaDiagnostic>.Builder diagnostics,
        int start,
        int end)
    {
        var quote = source.Content[start];
        var index = start + 1;
        while (index < end)
        {
            if (source.Content[index] == '\\')
            {
                index += 2;
                continue;
            }

            if (index < end && source.Content[index] == quote)
            {
                index++;
                tokens.Add(Token(JinjaTokenKind.StringLiteral, source.Content[start..index], source, lineMap, start, index - start));
                return index;
            }

            index++;
        }

        diagnostics.Add(Diagnostic(UnclosedStringCode, "Unclosed Jinja string literal.", source, lineMap, start, end - start));
        tokens.Add(Token(JinjaTokenKind.StringLiteral, source.Content[start..end], source, lineMap, start, end - start));
        return end;
    }

    private static void AddText(ImmutableArray<JinjaToken>.Builder tokens, JinjaTemplateSource source, LineMap lineMap, int start, int end, bool trimTrailing)
    {
        if (end <= start) return;
        var text = source.Content[start..end];
        if (trimTrailing) text = text.TrimEnd();
        if (text.Length > 0) tokens.Add(Token(JinjaTokenKind.Text, text, source, lineMap, start, end - start));
    }

    private static bool ConsumeTrimMarker(string source, ref int index)
    {
        if (index >= source.Length || source[index] != '-') return false;
        index++;
        return true;
    }

    private static int SkipWhitespace(string source, int index)
    {
        while (index < source.Length && char.IsWhiteSpace(source[index])) index++;
        return index;
    }

    private static Marker? FindNextMarker(string source, int start, JinjaSyntax syntax)
    {
        var candidates = new[]
        {
            new Marker(MarkerKind.Variable, syntax.VariableStart, -1),
            new Marker(MarkerKind.Statement, syntax.StatementStart, -1),
            new Marker(MarkerKind.Comment, syntax.CommentStart, -1)
        };

        Marker? result = null;
        foreach (var candidate in candidates)
        {
            var offset = source.IndexOf(candidate.Start, start, StringComparison.Ordinal);
            if (offset < 0) continue;
            var located = candidate with { Offset = offset };
            if (result is null || located.Offset < result.Value.Offset || (located.Offset == result.Value.Offset && located.Start.Length > result.Value.Start.Length)) result = located;
        }

        return result;
    }

    private static int GetOperatorLength(string source, int index, int end)
    {
        if (index + 1 < end)
        {
            var pair = source.Substring(index, 2);
            if (pair is "==" or "!=" or "<=" or ">=" or "//" or "**") return 2;
        }

        return source[index] is '+' or '-' or '*' or '/' or '%' or '~' or '=' or '<' or '>' or '|' or '.' or ':' ? 1 : 0;
    }

    private static bool IsIdentifierStart(char character) => char.IsLetter(character) || character == '_';
    private static bool IsIdentifierPart(char character) => char.IsLetterOrDigit(character) || character == '_';

    private static JinjaToken Token(JinjaTokenKind kind, string lexeme, JinjaTemplateSource source, LineMap lineMap, int offset, int length, bool trimLeft = false, bool trimRight = false) =>
        new(kind, lexeme, lineMap.SpanAt(source.Name, offset, length), trimLeft, trimRight);

    private static JinjaDiagnostic Diagnostic(string code, string message, JinjaTemplateSource source, LineMap lineMap, int offset, int length) =>
        new(code, message, JinjaDiagnosticSeverity.Error, lineMap.SpanAt(source.Name, offset, length));

    private enum MarkerKind { Variable, Statement, Comment }
    private readonly record struct Marker(MarkerKind Kind, string Start, int Offset);

    private sealed class LineMap
    {
        private readonly int[] starts;

        public LineMap(string source)
        {
            var values = new List<int> { 0 };
            for (var index = 0; index < source.Length; index++)
            {
                if (source[index] == '\n') values.Add(index + 1);
            }

            starts = values.ToArray();
        }

        public JinjaSourceSpan SpanAt(string sourceName, int offset, int length)
        {
            var boundedOffset = Math.Clamp(offset, 0, int.MaxValue);
            var lineIndex = Array.BinarySearch(starts, boundedOffset);
            if (lineIndex < 0) lineIndex = ~lineIndex - 1;
            if (lineIndex < 0) lineIndex = 0;
            return new JinjaSourceSpan(sourceName, boundedOffset, lineIndex + 1, boundedOffset - starts[lineIndex] + 1, length);
        }
    }
}
