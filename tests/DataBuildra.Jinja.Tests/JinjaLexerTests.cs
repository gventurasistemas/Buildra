using DataBuildra.Jinja;
using Xunit;

namespace DataBuildra.Jinja.Tests;

public sealed class JinjaLexerTests
{
    [Fact]
    public void TokenizesTextExpressionsStatementsCommentsAndSourcePositions()
    {
        var result = JinjaLexer.Tokenize(new JinjaTemplateSource(
            "model.sql",
            "Hello {{ user.name | upper }}{% if count >= 2 %}ok{% endif %}{# note #}"));

        Assert.Empty(result.Diagnostics);
        Assert.Collection(result.Tokens,
            token => AssertToken(token, JinjaTokenKind.Text, "Hello ", 1, 1),
            token => AssertToken(token, JinjaTokenKind.VariableStart, "{{", 1, 7),
            token => AssertToken(token, JinjaTokenKind.Identifier, "user", 1, 10),
            token => AssertToken(token, JinjaTokenKind.Operator, ".", 1, 14),
            token => AssertToken(token, JinjaTokenKind.Identifier, "name", 1, 15),
            token => AssertToken(token, JinjaTokenKind.Operator, "|", 1, 20),
            token => AssertToken(token, JinjaTokenKind.Identifier, "upper", 1, 22),
            token => AssertToken(token, JinjaTokenKind.VariableEnd, "}}", 1, 28),
            token => AssertToken(token, JinjaTokenKind.StatementStart, "{%", 1, 30),
            token => AssertToken(token, JinjaTokenKind.Identifier, "if", 1, 33),
            token => AssertToken(token, JinjaTokenKind.Identifier, "count", 1, 36),
            token => AssertToken(token, JinjaTokenKind.Operator, ">=", 1, 42),
            token => AssertToken(token, JinjaTokenKind.IntegerLiteral, "2", 1, 45),
            token => AssertToken(token, JinjaTokenKind.StatementEnd, "%}", 1, 47),
            token => AssertToken(token, JinjaTokenKind.Text, "ok", 1, 49),
            token => AssertToken(token, JinjaTokenKind.StatementStart, "{%", 1, 51),
            token => AssertToken(token, JinjaTokenKind.Identifier, "endif", 1, 54),
            token => AssertToken(token, JinjaTokenKind.StatementEnd, "%}", 1, 60),
            token => AssertToken(token, JinjaTokenKind.Comment, " note ", 1, 62),
            token => AssertToken(token, JinjaTokenKind.EndOfFile, string.Empty, 1, 72));
    }

    [Fact]
    public void PreservesTrimMarkersAndAppliesWhitespaceControlToTextTokens()
    {
        var result = JinjaLexer.Tokenize(new JinjaTemplateSource("trim.sql", "a \n {{- value -}}\n b"));

        Assert.Empty(result.Diagnostics);
        Assert.Collection(result.Tokens,
            token => AssertToken(token, JinjaTokenKind.Text, "a", 1, 1),
            token => AssertToken(token, JinjaTokenKind.VariableStart, "{{", 2, 2, trimLeft: true),
            token => AssertToken(token, JinjaTokenKind.Identifier, "value", 2, 6),
            token => AssertToken(token, JinjaTokenKind.VariableEnd, "}}", 2, 12, trimRight: true),
            token => AssertToken(token, JinjaTokenKind.Text, "b", 3, 2),
            token => AssertToken(token, JinjaTokenKind.EndOfFile, string.Empty, 3, 3));
    }

    [Fact]
    public void TokenizesStringsNumbersOperatorsAndPunctuation()
    {
        var result = JinjaLexer.Tokenize(new JinjaTemplateSource("expressions.sql", "{{ fn('x\\n', 12, 3.5, true, none) != [1, 2] }}"));

        Assert.Empty(result.Diagnostics);
        Assert.Contains(result.Tokens, token => token is { Kind: JinjaTokenKind.StringLiteral, Lexeme: "'x\\n'" });
        Assert.Contains(result.Tokens, token => token is { Kind: JinjaTokenKind.IntegerLiteral, Lexeme: "12" });
        Assert.Contains(result.Tokens, token => token is { Kind: JinjaTokenKind.FloatLiteral, Lexeme: "3.5" });
        Assert.Contains(result.Tokens, token => token is { Kind: JinjaTokenKind.Operator, Lexeme: "!=" });
        Assert.Equal(9, result.Tokens.Count(token => token.Kind == JinjaTokenKind.Punctuation));
    }

    [Fact]
    public void ReportsInvalidAndUnclosedInputWithoutSynthesizingSuccess()
    {
        var result = JinjaLexer.Tokenize(new JinjaTemplateSource("invalid.sql", "{{ @"));

        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "JINJA1001");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "JINJA1002");
        Assert.Equal(JinjaTokenKind.EndOfFile, result.Tokens[^1].Kind);
    }

    private static void AssertToken(JinjaToken token, JinjaTokenKind kind, string lexeme, int line, int column, bool trimLeft = false, bool trimRight = false)
    {
        Assert.Equal(kind, token.Kind);
        Assert.Equal(lexeme, token.Lexeme);
        Assert.Equal(line, token.Span.Line);
        Assert.Equal(column, token.Span.Column);
        Assert.Equal(trimLeft, token.TrimLeft);
        Assert.Equal(trimRight, token.TrimRight);
    }
}
