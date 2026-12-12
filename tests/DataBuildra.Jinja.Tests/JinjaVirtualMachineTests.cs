using DataBuildra.Jinja;
using Xunit;

namespace DataBuildra.Jinja.Tests;

public sealed class JinjaVirtualMachineTests
{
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
}
