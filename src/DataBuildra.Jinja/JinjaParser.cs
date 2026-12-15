using System.Collections.Immutable;

namespace DataBuildra.Jinja;

public abstract record JinjaNode(JinjaSourceSpan Span);
public sealed record JinjaTemplate(ImmutableArray<JinjaNode> Nodes);
public sealed record JinjaTextNode(string Text, JinjaSourceSpan Span) : JinjaNode(Span);
public sealed record JinjaOutputNode(JinjaExpression Expression, JinjaSourceSpan Span) : JinjaNode(Span);
public sealed record JinjaIfBranch(JinjaExpression Condition, ImmutableArray<JinjaNode> Body, JinjaSourceSpan Span);
public sealed record JinjaIfNode(ImmutableArray<JinjaIfBranch> Branches, ImmutableArray<JinjaNode> ElseBody, JinjaSourceSpan Span) : JinjaNode(Span);
public sealed record JinjaSetNode(string Name, JinjaExpression Value, JinjaSourceSpan Span) : JinjaNode(Span);
public sealed record JinjaForNode(string Target, JinjaExpression Iterable, ImmutableArray<JinjaNode> Body, ImmutableArray<JinjaNode> ElseBody, JinjaSourceSpan Span) : JinjaNode(Span);
public sealed record JinjaMacroParameter(string Name, JinjaExpression? DefaultValue, JinjaSourceSpan Span);
public sealed record JinjaMacroNode(string Name, ImmutableArray<JinjaMacroParameter> Parameters, ImmutableArray<JinjaNode> Body, JinjaSourceSpan Span) : JinjaNode(Span);
public sealed record JinjaCallBlockNode(JinjaCallExpression Call, ImmutableArray<JinjaNode> Body, JinjaSourceSpan Span) : JinjaNode(Span);
public sealed record JinjaIncludeNode(string TemplateName, JinjaSourceSpan Span) : JinjaNode(Span);
public sealed record JinjaExtendsNode(string TemplateName, JinjaSourceSpan Span) : JinjaNode(Span);
public sealed record JinjaBlockNode(string Name, ImmutableArray<JinjaNode> Body, JinjaSourceSpan Span) : JinjaNode(Span);
public sealed record JinjaImportNode(string TemplateName, string? Namespace, ImmutableArray<(string Name, string Alias)> Names, JinjaSourceSpan Span) : JinjaNode(Span);
public sealed record JinjaExpressionStatementNode(JinjaExpression Expression, JinjaSourceSpan Span) : JinjaNode(Span);
public sealed record JinjaStatementNode(string Name, ImmutableArray<JinjaNode> Body, JinjaSourceSpan Span) : JinjaNode(Span);
public abstract record JinjaExpression(JinjaSourceSpan Span);
public sealed record JinjaLiteralExpression(string Value, JinjaSourceSpan Span) : JinjaExpression(Span);
public sealed record JinjaNameExpression(string Name, JinjaSourceSpan Span) : JinjaExpression(Span);
public sealed record JinjaUnaryExpression(string Operator, JinjaExpression Operand, JinjaSourceSpan Span) : JinjaExpression(Span);
public sealed record JinjaBinaryExpression(JinjaExpression Left, string Operator, JinjaExpression Right, JinjaSourceSpan Span) : JinjaExpression(Span);
public sealed record JinjaMemberExpression(JinjaExpression Target, string Member, JinjaSourceSpan Span) : JinjaExpression(Span);
public sealed record JinjaIndexExpression(JinjaExpression Target, JinjaExpression Index, JinjaSourceSpan Span) : JinjaExpression(Span);
public sealed record JinjaCallArgument(string? Name, JinjaExpression Value);
public sealed record JinjaCallExpression(JinjaExpression Target, ImmutableArray<JinjaCallArgument> Arguments, JinjaSourceSpan Span) : JinjaExpression(Span);
public sealed record JinjaParseResult(JinjaTemplate Template, ImmutableArray<JinjaDiagnostic> Diagnostics)
{ public bool Success => Diagnostics.All(d => d.Severity != JinjaDiagnosticSeverity.Error); }

public static class JinjaParser
{
    public static JinjaParseResult Parse(JinjaTemplateSource source, JinjaEnvironmentOptions? options = null)
    {
        var lexer = JinjaLexer.Tokenize(source, options); var p = new Parser(lexer.Tokens, lexer.Diagnostics, options?.Limits ?? new JinjaExecutionLimits());
        return new(new(p.Body(ImmutableHashSet<string>.Empty).ToImmutableArray()), p.Diagnostics.ToImmutable());
    }

    private sealed class Parser
    {
        private readonly ImmutableArray<JinjaToken> tokens; private readonly JinjaExecutionLimits limits; private int pos; private int depth;
        public Parser(ImmutableArray<JinjaToken> tokens, ImmutableArray<JinjaDiagnostic> diagnostics, JinjaExecutionLimits limits) { this.tokens = tokens; Diagnostics = diagnostics.ToBuilder(); this.limits = limits; }
        public ImmutableArray<JinjaDiagnostic>.Builder Diagnostics { get; }
        private JinjaToken Current => tokens[Math.Min(pos, tokens.Length - 1)];
        private JinjaToken Take() => tokens[Math.Min(pos++, tokens.Length - 1)];
        public List<JinjaNode> Body(ImmutableHashSet<string> stops)
        {
            var nodes = new List<JinjaNode>();
            while (Current.Kind != JinjaTokenKind.EndOfFile)
            {
                if (Current.Kind == JinjaTokenKind.Text) { var t = Take(); nodes.Add(new JinjaTextNode(t.Lexeme, t.Span)); continue; }
                if (Current.Kind == JinjaTokenKind.Comment) { Take(); continue; }
                if (Current.Kind == JinjaTokenKind.VariableStart) { var outputStart = Take(); var e = Expression(); Expect(JinjaTokenKind.VariableEnd); nodes.Add(new JinjaOutputNode(e, outputStart.Span)); continue; }
                if (Current.Kind != JinjaTokenKind.StatementStart) { Error("JINJA2001", "Unexpected token.", Take()); continue; }
                var keyword = TagKeyword(); if (stops.Contains(keyword)) return nodes;
                var statementStart = Take(); Take();
                if (keyword == "if") { nodes.Add(If(statementStart)); continue; }
                if (keyword == "set") { nodes.Add(Set(statementStart)); continue; }
                if (keyword == "for") { nodes.Add(For(statementStart)); continue; }
                if (keyword == "macro") { nodes.Add(Macro(statementStart)); continue; }
                if (keyword == "call") { nodes.Add(CallBlock(statementStart)); continue; }
                if (keyword == "include") { nodes.Add(Include(statementStart)); continue; }
                if (keyword == "extends") { var include = Include(statementStart); nodes.Add(new JinjaExtendsNode(include.TemplateName, statementStart.Span)); continue; }
                if (keyword == "block") { nodes.Add(Block(statementStart)); continue; }
                if (keyword is "import" or "from") { nodes.Add(Import(statementStart, keyword == "from")); continue; }
                if (keyword == "config") { nodes.Add(Config(statementStart)); continue; }
                if (keyword == "statement") { nodes.Add(Statement(statementStart)); continue; }
                Error("JINJA2001", $"Unexpected closing or unsupported statement '{keyword}'.", statementStart); SkipTag();
            }
            return nodes;
        }
        private JinjaIfNode If(JinjaToken start)
        {
            if (++depth > limits.MaxTemplateDepth) Error("JINJA2002", "Maximum parse nesting depth exceeded.", start);
            var branches = ImmutableArray.CreateBuilder<JinjaIfBranch>(); var condition = Expression(); Expect(JinjaTokenKind.StatementEnd); var body = Body(Stops("elif", "else", "endif")); branches.Add(new(condition, body.ToImmutableArray(), start.Span));
            while (TagKeyword() == "elif") { var tag = Take(); Take(); var c = Expression(); Expect(JinjaTokenKind.StatementEnd); var b = Body(Stops("elif", "else", "endif")); branches.Add(new(c, b.ToImmutableArray(), tag.Span)); }
            ImmutableArray<JinjaNode> otherwise = [];
            if (TagKeyword() == "else") { Take(); Take(); Expect(JinjaTokenKind.StatementEnd); otherwise = Body(Stops("endif")).ToImmutableArray(); }
            if (TagKeyword() == "endif") { Take(); Take(); Expect(JinjaTokenKind.StatementEnd); } else Error("JINJA2001", "Expected endif.", Current);
            depth--; return new(branches.ToImmutable(), otherwise, start.Span);
        }
        private JinjaSetNode Set(JinjaToken start)
        {
            var name = Take();
            if (name.Kind != JinjaTokenKind.Identifier) Error("JINJA2001", "Expected set variable name.", name);
            if (Current is { Kind: JinjaTokenKind.Operator, Lexeme: "=" }) Take(); else Error("JINJA2001", "Expected '=' in set statement.", Current);
            var value = Expression(); Expect(JinjaTokenKind.StatementEnd); return new(name.Lexeme, value, start.Span);
        }
        private JinjaForNode For(JinjaToken start)
        {
            if (++depth > limits.MaxTemplateDepth) Error("JINJA2002", "Maximum parse nesting depth exceeded.", start);
            var target = Take();
            if (target.Kind != JinjaTokenKind.Identifier) Error("JINJA2001", "Expected loop target.", target);
            if (Current is { Kind: JinjaTokenKind.Identifier, Lexeme: "in" }) Take(); else Error("JINJA2001", "Expected 'in' in for statement.", Current);
            var iterable = Expression(); Expect(JinjaTokenKind.StatementEnd);
            var body = Body(Stops("else", "endfor")).ToImmutableArray(); ImmutableArray<JinjaNode> otherwise = [];
            if (TagKeyword() == "else") { Take(); Take(); Expect(JinjaTokenKind.StatementEnd); otherwise = Body(Stops("endfor")).ToImmutableArray(); }
            if (TagKeyword() == "endfor") { Take(); Take(); Expect(JinjaTokenKind.StatementEnd); } else Error("JINJA2001", "Expected endfor.", Current);
            depth--; return new(target.Lexeme, iterable, body, otherwise, start.Span);
        }
        private JinjaMacroNode Macro(JinjaToken start)
        {
            if (++depth > limits.MaxTemplateDepth) Error("JINJA2002", "Maximum parse nesting depth exceeded.", start);
            var name = Take();
            if (name.Kind != JinjaTokenKind.Identifier) Error("JINJA2001", "Expected macro name.", name);
            ExpectPunctuation("("); var parameters = ImmutableArray.CreateBuilder<JinjaMacroParameter>();
            while (Current.Lexeme != ")" && Current.Kind != JinjaTokenKind.EndOfFile)
            {
                var parameter = Take();
                if (parameter.Kind != JinjaTokenKind.Identifier) Error("JINJA2001", "Expected macro parameter name.", parameter);
                JinjaExpression? defaultValue = null;
                if (Current is { Kind: JinjaTokenKind.Operator, Lexeme: "=" }) { Take(); defaultValue = Expression(); }
                parameters.Add(new(parameter.Lexeme, defaultValue, parameter.Span));
                if (Current.Lexeme != ",") break; Take();
            }
            ExpectPunctuation(")"); Expect(JinjaTokenKind.StatementEnd);
            var body = Body(Stops("endmacro")).ToImmutableArray();
            if (TagKeyword() == "endmacro") { Take(); Take(); Expect(JinjaTokenKind.StatementEnd); } else Error("JINJA2001", "Expected endmacro.", Current);
            depth--; return new(name.Lexeme, parameters.ToImmutable(), body, start.Span);
        }
        private JinjaCallBlockNode CallBlock(JinjaToken start)
        {
            if (++depth > limits.MaxTemplateDepth) Error("JINJA2002", "Maximum parse nesting depth exceeded.", start);
            var call = Expression() as JinjaCallExpression;
            if (call is null) { Error("JINJA2001", "Expected macro call in call block.", Current); call = new JinjaCallExpression(new JinjaNameExpression(string.Empty, start.Span), [], start.Span); }
            Expect(JinjaTokenKind.StatementEnd); var body = Body(Stops("endcall")).ToImmutableArray();
            if (TagKeyword() == "endcall") { Take(); Take(); Expect(JinjaTokenKind.StatementEnd); } else Error("JINJA2001", "Expected endcall.", Current);
            depth--; return new(call, body, start.Span);
        }
        private JinjaIncludeNode Include(JinjaToken start)
        {
            var name = Take();
            if (name.Kind != JinjaTokenKind.StringLiteral) Error("JINJA2001", "Include requires a literal template name.", name);
            Expect(JinjaTokenKind.StatementEnd);
            return new(name.Lexeme.Trim('\'', '"'), start.Span);
        }
        private JinjaBlockNode Block(JinjaToken start)
        {
            if (++depth > limits.MaxTemplateDepth) Error("JINJA2002", "Maximum parse nesting depth exceeded.", start);
            var name = Take();
            if (name.Kind != JinjaTokenKind.Identifier) Error("JINJA2001", "Expected block name.", name);
            Expect(JinjaTokenKind.StatementEnd);
            var body = Body(Stops("endblock")).ToImmutableArray();
            if (TagKeyword() == "endblock") { Take(); Take(); Expect(JinjaTokenKind.StatementEnd); } else Error("JINJA2001", "Expected endblock.", Current);
            depth--; return new(name.Lexeme, body, start.Span);
        }
        private JinjaImportNode Import(JinjaToken start, bool selective)
        {
            var path = Take();
            if (path.Kind != JinjaTokenKind.StringLiteral) Error("JINJA2001", "Import requires a literal template name.", path);
            var keyword = Take();
            if (keyword.Kind != JinjaTokenKind.Identifier || keyword.Lexeme != (selective ? "import" : "as")) Error("JINJA2001", selective ? "Expected import." : "Expected as.", keyword);
            string? namespaceName = null;
            var names = ImmutableArray.CreateBuilder<(string Name, string Alias)>();
            if (!selective)
            {
                var alias = Take(); if (alias.Kind != JinjaTokenKind.Identifier) Error("JINJA2001", "Expected namespace name.", alias); namespaceName = alias.Lexeme;
            }
            else
            {
                do
                {
                    var name = Take(); if (name.Kind != JinjaTokenKind.Identifier) Error("JINJA2001", "Expected imported name.", name);
                    var alias = name.Lexeme;
                    if (Current is { Kind: JinjaTokenKind.Identifier, Lexeme: "as" }) { Take(); var token = Take(); if (token.Kind != JinjaTokenKind.Identifier) Error("JINJA2001", "Expected import alias.", token); alias = token.Lexeme; }
                    names.Add((name.Lexeme, alias));
                    if (Current.Lexeme != ",") break; Take();
                } while (Current.Kind is not (JinjaTokenKind.StatementEnd or JinjaTokenKind.EndOfFile));
            }
            Expect(JinjaTokenKind.StatementEnd);
            return new(path.Lexeme.Trim('\'', '"'), namespaceName, names.ToImmutable(), start.Span);
        }
        private JinjaExpressionStatementNode Config(JinjaToken start)
        {
            ExpectPunctuation("(");
            var arguments = ImmutableArray.CreateBuilder<JinjaCallArgument>();
            if (Current.Lexeme != ")")
            {
                do
                {
                    string? name = null;
                    if (Current.Kind == JinjaTokenKind.Identifier && pos + 1 < tokens.Length && tokens[pos + 1] is { Kind: JinjaTokenKind.Operator, Lexeme: "=" }) { name = Take().Lexeme; Take(); }
                    arguments.Add(new(name, Expression()));
                    if (Current.Lexeme != ",") break;
                    Take();
                } while (true);
            }
            ExpectPunctuation(")");
            Expect(JinjaTokenKind.StatementEnd);
            return new(new JinjaCallExpression(new JinjaNameExpression("config", start.Span), arguments.ToImmutable(), start.Span), start.Span);
        }
        private JinjaStatementNode Statement(JinjaToken start)
        {
            if (++depth > limits.MaxTemplateDepth) Error("JINJA2002", "Maximum parse nesting depth exceeded.", start);
            var name = Take();
            if (name.Kind != JinjaTokenKind.Identifier) Error("JINJA2001", "Expected statement name.", name);
            Expect(JinjaTokenKind.StatementEnd);
            var body = Body(Stops("endstatement")).ToImmutableArray();
            if (TagKeyword() == "endstatement") { Take(); Take(); Expect(JinjaTokenKind.StatementEnd); } else Error("JINJA2001", "Expected endstatement.", Current);
            depth--; return new(name.Lexeme, body, start.Span);
        }
        private JinjaExpression Expression(int min = 0)
        {
            var t = Take(); JinjaExpression left = t.Kind switch { JinjaTokenKind.Identifier when t.Lexeme is "true" or "false" or "none" => new JinjaLiteralExpression(t.Lexeme, t.Span), JinjaTokenKind.Identifier => new JinjaNameExpression(t.Lexeme, t.Span), JinjaTokenKind.IntegerLiteral or JinjaTokenKind.FloatLiteral or JinjaTokenKind.StringLiteral => new JinjaLiteralExpression(t.Lexeme, t.Span), JinjaTokenKind.Operator when t.Lexeme is "-" or "+" or "not" => new JinjaUnaryExpression(t.Lexeme, Expression(7), t.Span), JinjaTokenKind.Punctuation when t.Lexeme == "(" => Parenthesized(t), _ => Bad(t) };
            while (true)
            {
                if (Current.Kind == JinjaTokenKind.Operator && Current.Lexeme == ".") { Take(); var name = Take(); if (name.Kind != JinjaTokenKind.Identifier) Error("JINJA2001", "Expected member name.", name); left = new JinjaMemberExpression(left, name.Lexeme, left.Span); continue; }
                if (Current is { Kind: JinjaTokenKind.Punctuation, Lexeme: "[" }) { Take(); var index = Expression(); ExpectPunctuation("]"); left = new JinjaIndexExpression(left, index, left.Span); continue; }
                if (Current is { Kind: JinjaTokenKind.Punctuation, Lexeme: "(" }) { Take(); var args = ImmutableArray.CreateBuilder<JinjaCallArgument>(); if (Current.Lexeme != ")") { do { string? name = null; if (Current.Kind == JinjaTokenKind.Identifier && pos + 1 < tokens.Length && tokens[pos + 1] is { Kind: JinjaTokenKind.Operator, Lexeme: "=" }) { name = Take().Lexeme; Take(); } args.Add(new(name, Expression())); if (Current.Lexeme != ",") break; Take(); } while (true); } ExpectPunctuation(")"); left = new JinjaCallExpression(left, args.ToImmutable(), left.Span); continue; }
                var precedence = Precedence(Current); if (precedence < min) break; var op = Take(); left = new JinjaBinaryExpression(left, op.Lexeme, Expression(precedence + 1), left.Span);
            }
            return left;
        }
        private JinjaExpression Parenthesized(JinjaToken t) { var e = Expression(); ExpectPunctuation(")"); return e; }
        private JinjaLiteralExpression Bad(JinjaToken t) { Error("JINJA2001", "Expected expression.", t); return new JinjaLiteralExpression(string.Empty, t.Span); }
        private void Expect(JinjaTokenKind kind) { if (Current.Kind == kind) Take(); else Error("JINJA2001", $"Expected {kind}.", Current); }
        private void ExpectPunctuation(string value) { if (Current is { Kind: JinjaTokenKind.Punctuation } t && t.Lexeme == value) Take(); else Error("JINJA2001", $"Expected '{value}'.", Current); }
        private void SkipTag() { while (Current.Kind is not (JinjaTokenKind.StatementEnd or JinjaTokenKind.EndOfFile)) Take(); if (Current.Kind == JinjaTokenKind.StatementEnd) Take(); }
        private string TagKeyword() => Current.Kind == JinjaTokenKind.StatementStart && pos + 1 < tokens.Length && tokens[pos + 1].Kind == JinjaTokenKind.Identifier ? tokens[pos + 1].Lexeme : string.Empty;
        private void Error(string code, string message, JinjaToken t) => Diagnostics.Add(new(code, message, JinjaDiagnosticSeverity.Error, t.Span));
        private static ImmutableHashSet<string> Stops(params string[] values) => values.ToImmutableHashSet(StringComparer.Ordinal);
        private static int Precedence(JinjaToken t) => t.Kind == JinjaTokenKind.Operator ? t.Lexeme switch { "|" => 0, "or" => 1, "and" => 2, "==" or "!=" or "<" or ">" or "<=" or ">=" => 3, "+" or "-" or "~" => 4, "*" or "/" or "//" or "%" => 5, "**" => 6, _ => -1 } : t.Kind == JinjaTokenKind.Identifier && t.Lexeme is "and" or "or" ? (t.Lexeme == "and" ? 2 : 1) : -1;
    }
}
