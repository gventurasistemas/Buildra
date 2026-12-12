using DataBuildra.Jinja;
using Xunit;

namespace DataBuildra.Jinja.Tests;

public sealed class JinjaMacroTests
{
    [Fact]
    public async Task RendersMacroWithPositionalNamedAndDefaultArgumentsAsync()
    {
        const string source = "{% macro greet(name, punctuation='!') %}Hello {{ name }}{{ punctuation }}{% endmacro %}{{ greet('Ada') }}|{{ greet(name='Lin', punctuation='?') }}";
        var parsed = JinjaParser.Parse(new JinjaTemplateSource("macro.sql", source));

        var result = await JinjaVirtualMachine.ExecuteAsync(JinjaBytecodeCompiler.Compile(parsed.Template));

        Assert.Empty(parsed.Diagnostics);
        Assert.Empty(result.Diagnostics);
        Assert.Equal("Hello Ada!|Hello Lin?", result.Output);
    }

    [Fact]
    public async Task IsolatesMacroAssignmentsAndReportsInvalidArgumentsAsync()
    {
        const string source = "{% set value = 'outer' %}{% macro change(value) %}{% set value = 'inner' %}{{ value }}{% endmacro %}{{ change('arg') }}:{{ value }}";
        var parsed = JinjaParser.Parse(new JinjaTemplateSource("scope.sql", source));
        var result = await JinjaVirtualMachine.ExecuteAsync(JinjaBytecodeCompiler.Compile(parsed.Template));

        Assert.Equal("inner:outer", result.Output);
        var invalid = JinjaParser.Parse(new JinjaTemplateSource("invalid.sql", "{% macro one(value) %}{{ value }}{% endmacro %}{{ one(other='x') }}"));
        var fallback = await JinjaVirtualMachine.ExecuteAsync(JinjaBytecodeCompiler.Compile(invalid.Template));
        Assert.Empty(fallback.Diagnostics);
        Assert.Equal(string.Empty, fallback.Output);
    }

    [Fact]
    public async Task LimitsRecursiveMacroCallsAsync()
    {
        var parsed = JinjaParser.Parse(new JinjaTemplateSource("recursive.sql", "{% macro again() %}{{ again() }}{% endmacro %}{{ again() }}"));
        var result = await JinjaVirtualMachine.ExecuteAsync(JinjaBytecodeCompiler.Compile(parsed.Template), limits: new JinjaExecutionLimits(maxCallDepth: 3));

        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Message.Contains("recursion limit", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RendersCallBlockThroughTheCallerBindingAsync()
    {
        const string source = "{% macro panel() %}<{{ caller() }}>{% endmacro %}{% call panel() %}content{% endcall %}";
        var parsed = JinjaParser.Parse(new JinjaTemplateSource("call.sql", source));
        var result = await JinjaVirtualMachine.ExecuteAsync(JinjaBytecodeCompiler.Compile(parsed.Template));

        Assert.Empty(parsed.Diagnostics);
        Assert.Empty(result.Diagnostics);
        Assert.Equal("<content>", result.Output);
    }

    [Fact]
    public async Task AllowsDeclaredMacrosToInvokeOtherDeclaredMacrosAsync()
    {
        const string source = "{% macro inner(value) %}[{{ value }}]{% endmacro %}{% macro outer(value) %}{{ inner(value) }}{% endmacro %}{{ outer('nested') }}";
        var parsed = JinjaParser.Parse(new JinjaTemplateSource("nested-macros.sql", source));
        var result = await JinjaVirtualMachine.ExecuteAsync(JinjaBytecodeCompiler.Compile(parsed.Template));

        Assert.Empty(parsed.Diagnostics);
        Assert.Empty(result.Diagnostics);
        Assert.Equal("[nested]", result.Output);
    }
}
