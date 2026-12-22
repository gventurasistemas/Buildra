using DataBuildra.Jinja;
using Xunit;

namespace DataBuildra.Jinja.Tests;

public sealed class JinjaVirtualMachineTests
{
    [Fact]
    public async Task ExecutesStatementOnlyThroughExplicitCallbackAsync()
    {
        var parsed = JinjaParser.Parse(new JinjaTemplateSource("statement.sql", "{% statement inspect %}select {{ value }}{% endstatement %}"));
        string? name = null;
        var result = await JinjaVirtualMachine.ExecuteAsync(JinjaBytecodeCompiler.Compile(parsed.Template), new Dictionary<string, JinjaValue> { ["value"] = JinjaValue.From(7L) }, statementExecutor: (statementName, body, variables, token) => { name = statementName; Assert.Equal(2, body.Length); Assert.Equal(7L, variables["value"].Integral); return Task.CompletedTask; });

        Assert.True(result.Success);
        Assert.Empty(result.Output);
        Assert.Equal("inspect", name);
    }
    [Fact]
    public async Task RendersBytecodeWithValuesAndScopesAsync()
    {
        var parsed = JinjaParser.Parse(new JinjaTemplateSource("vm.sql", "{% set answer = 1 + 2 %}value={{ answer }}"));
        var result = await JinjaVirtualMachine.ExecuteAsync(JinjaBytecodeCompiler.Compile(parsed.Template), new Dictionary<string, JinjaValue>());

        Assert.Equal("value=3", result.Output);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public async Task ExecutesConditionalJumpAndReportsUndefinedNamesAsync()
    {
        var parsed = JinjaParser.Parse(new JinjaTemplateSource("if.sql", "{% if enabled %}yes{% else %}no{% endif %}{{ missing }}"));
        var result = await JinjaVirtualMachine.ExecuteAsync(JinjaBytecodeCompiler.Compile(parsed.Template), new Dictionary<string, JinjaValue> { ["enabled"] = JinjaValue.From(false) });

        Assert.Equal("no", result.Output);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "JINJA4001");
    }

    [Fact]
    public async Task EnforcesCancellationInstructionAndOutputBudgetsAsync()
    {
        var bytecode = new JinjaBytecode([new(JinjaOpCode.Jump, 0)], [], [new JinjaSourceSpan("loop", 0, 1, 1)]);
        var limited = await JinjaVirtualMachine.ExecuteAsync(bytecode, limits: new JinjaExecutionLimits(maxInstructions: 3));
        Assert.Contains(limited.Diagnostics, diagnostic => diagnostic.Code == "JINJA4002");

        using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
        var cancelled = await JinjaVirtualMachine.ExecuteAsync(JinjaBytecodeCompiler.Compile(JinjaParser.Parse(new JinjaTemplateSource("x", "x")).Template), cancellationToken: cancellation.Token);
        Assert.Contains(cancelled.Diagnostics, diagnostic => diagnostic.Code == "JINJA4003");
    }

    [Fact]
    public async Task SharesInstructionBudgetAcrossRecursiveMacroFramesAsync()
    {
        const string template = "{% macro descend(value) %}{% if value == 0 %}done{% else %}{{ descend(value - 1) }}{% endif %}{% endmacro %}{{ descend(8) }}";
        var parsed = JinjaParser.Parse(new JinjaTemplateSource("recursive.sql", template));

        var result = await JinjaVirtualMachine.ExecuteAsync(
            JinjaBytecodeCompiler.Compile(parsed.Template),
            limits: new JinjaExecutionLimits(maxInstructions: 20, maxCallDepth: 16));

        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "JINJA4002");
    }

    [Fact]
    public async Task ConvertsLoaderTimeoutIntoStructuredDiagnosticAsync()
    {
        var result = await JinjaVirtualMachine.RenderAsync(
            new JinjaTemplateSource("main", "{% include 'slow' %}"),
            new SlowLoader(),
            limits: new JinjaExecutionLimits(maxExecutionTime: TimeSpan.FromMilliseconds(20)));

        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code is "JINJA4003" or "JINJA4005");
    }

    [Fact]
    public async Task ExecutesForElseWithLoopScopeRestoredAfterwardsAsync()
    {
        var source = new JinjaTemplateSource("for.sql", "{% for item in items %}{{ item }}{% else %}empty{% endfor %}:{{ item }}");
        var bytecode = JinjaBytecodeCompiler.Compile(JinjaParser.Parse(source).Template);
        var values = new Dictionary<string, JinjaValue> { ["items"] = JinjaValue.From(new[] { JinjaValue.From(1L), JinjaValue.From(2L) }), ["item"] = JinjaValue.From("outside") };

        var populated = await JinjaVirtualMachine.ExecuteAsync(bytecode, values);
        var empty = await JinjaVirtualMachine.ExecuteAsync(bytecode, new Dictionary<string, JinjaValue> { ["items"] = JinjaValue.From(Array.Empty<JinjaValue>()), ["item"] = JinjaValue.From("outside") });

        Assert.Equal("12:outside", populated.Output);
        Assert.Equal("empty:outside", empty.Output);
    }

    [Fact]
    public async Task ShortCircuitsAndAndOrWithoutResolvingSkippedNameAsync()
    {
        var parsed = JinjaParser.Parse(new JinjaTemplateSource("short.sql", "{{ false and missing }}:{{ true or missing }}"));
        var result = await JinjaVirtualMachine.ExecuteAsync(JinjaBytecodeCompiler.Compile(parsed.Template));

        Assert.Equal("False:True", result.Output);
        Assert.DoesNotContain(result.Diagnostics, diagnostic => diagnostic.Code == "JINJA4001");
    }

    [Fact]
    public void LexerAndParserDoNotThrowForDeterministicAdversarialInputs()
    {
        var random = new Random(2814);
        const string alphabet = "{%}#'\"()[]_abcdefghijklmnopqrstuvwxyz0123456789\0\r\n";
        for (var sample = 0; sample < 256; sample++)
        {
            var content = new string(Enumerable.Range(0, random.Next(0, 257))
                .Select(_ => alphabet[random.Next(alphabet.Length)]).ToArray());
            var source = new JinjaTemplateSource($"fuzz-{sample}", content);

            var lexer = Record.Exception(() => JinjaLexer.Tokenize(source));
            var parser = Record.Exception(() => JinjaParser.Parse(source));

            Assert.Null(lexer);
            Assert.Null(parser);
        }
    }

    [Theory]
    [InlineData("open")]
    [InlineData("system")]
    [InlineData("fetch")]
    [InlineData("env")]
    public async Task DefaultEnvironmentDoesNotExposeIoOrProcessFunctionsAsync(string function)
    {
        var source = new JinjaTemplateSource("sandbox.sql", $"{{{{ {function}('untrusted') }}}}");
        var result = await JinjaVirtualMachine.ExecuteAsync(JinjaBytecodeCompiler.Compile(JinjaParser.Parse(source).Template));

        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Message.Contains("Unsupported Jinja callable", StringComparison.Ordinal));
    }

    private sealed class SlowLoader : IJinjaTemplateLoader
    {
        public async ValueTask<JinjaTemplateSource?> TryLoadAsync(string name, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return null;
        }
    }
}
