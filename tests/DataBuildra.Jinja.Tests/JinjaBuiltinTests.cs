using DataBuildra.Jinja;
using Xunit;

namespace DataBuildra.Jinja.Tests;

public sealed class JinjaBuiltinTests
{
    [Fact]
    public void InvokesRegisteredFiltersAndFunctionsWithTypedArguments()
    {
        var builtins = JinjaBuiltins.Create();

        Assert.Equal("HELLO", builtins.InvokeFilter("upper", [JinjaValue.From("hello")]).Text);
        Assert.Equal("a,b", builtins.InvokeFilter("join", [JinjaValue.From(new[] { JinjaValue.From("a"), JinjaValue.From("b") }), JinjaValue.From(",")]).Text);
        Assert.Equal(3L, builtins.InvokeFilter("length", [JinjaValue.From("abc")]).Integral);
        Assert.Equal(3, builtins.InvokeFunction("range", [JinjaValue.From(3L)]).List.Length);
    }

    [Fact]
    public void CoversTheDocumentedBuiltinSubset()
    {
        var builtins = JinjaBuiltins.Create();
        var text = JinjaValue.From(" aBc ");
        var values = JinjaValue.From(new[] { JinjaValue.From("b"), JinjaValue.From("a") });

        Assert.Equal(" abc ", builtins.InvokeFilter("lower", [text]).Text);
        Assert.Equal(" ABC ", builtins.InvokeFilter("upper", [text]).Text);
        Assert.Equal("aBc", builtins.InvokeFilter("trim", [text]).Text);
        Assert.Equal("x", builtins.InvokeFilter("default", [JinjaValue.Undefined, JinjaValue.From("x")]).Text);
        Assert.Equal(" xc ", builtins.InvokeFilter("replace", [text, JinjaValue.From("aB"), JinjaValue.From("x")]).Text);
        Assert.Equal(12L, builtins.InvokeFilter("int", [JinjaValue.From("12")]).Integral);
        Assert.Equal(1.5, builtins.InvokeFilter("float", [JinjaValue.From("1.5")]).FloatingPoint);
        Assert.Equal(2, builtins.InvokeFilter("list", [JinjaValue.From("ab")]).List.Length);
        Assert.Equal("a", builtins.InvokeFilter("sort", [values]).List[0].Text);
        Assert.Equal(0L, builtins.InvokeFunction("range", [JinjaValue.From(1L)]).List[0].Integral);
    }

    [Fact]
    public void TestsAndErrorsAreExplicit()
    {
        var builtins = JinjaBuiltins.Create();

        Assert.True(builtins.InvokeTest("defined", [JinjaValue.From("x")]).Boolean);
        Assert.True(builtins.InvokeTest("none", [JinjaValue.None]).Boolean);
        Assert.False(builtins.InvokeTest("defined", [JinjaValue.Undefined]).Boolean);
        Assert.False(builtins.InvokeTest("none", [JinjaValue.From("x")]).Boolean);
        Assert.Throws<JinjaValueException>(() => builtins.InvokeFilter("unknown", [JinjaValue.None]));
        Assert.Throws<JinjaValueException>(() => builtins.InvokeFilter("lower", [JinjaValue.From(1L)]));
        Assert.Throws<JinjaValueException>(() => builtins.InvokeFilter("map", [JinjaValue.From("not-a-list")]));
        Assert.Throws<JinjaValueException>(() => builtins.WithFilter("upper", _ => JinjaValue.None));
    }

    [Fact]
    public async Task RendersChainedFiltersThroughParserBytecodeAndVmAsync()
    {
        var parsed = JinjaParser.Parse(new JinjaTemplateSource("filters.sql", "{{ ' hello ' | trim | upper }}"));
        var result = await JinjaVirtualMachine.ExecuteAsync(JinjaBytecodeCompiler.Compile(parsed.Template));

        Assert.Empty(parsed.Diagnostics);
        Assert.Empty(result.Diagnostics);
        Assert.Equal("HELLO", result.Output);
    }

    [Fact]
    public async Task RendersRegisteredFunctionThroughVmAsync()
    {
        var parsed = JinjaParser.Parse(new JinjaTemplateSource("range.sql", "{{ range(3) | join('-') }}"));
        var result = await JinjaVirtualMachine.ExecuteAsync(JinjaBytecodeCompiler.Compile(parsed.Template));

        Assert.Empty(result.Diagnostics);
        Assert.Equal("0-1-2", result.Output);
    }

    [Fact]
    public async Task RejectsRangeThatExceedsTheSandboxCollectionLimitAsync()
    {
        var parsed = JinjaParser.Parse(new JinjaTemplateSource("range-limit.sql", $"{{{{ range({JinjaValue.MaximumCollectionItems + 1}) }}}}"));
        var result = await JinjaVirtualMachine.ExecuteAsync(JinjaBytecodeCompiler.Compile(parsed.Template));

        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "JINJA4004");
    }

    [Fact]
    public async Task RendersCollectionFiltersAndCustomImmutableRegistryThroughVmAsync()
    {
        var values = JinjaValue.From(new JinjaValue[]
        {
            JinjaValue.From(new Dictionary<string, JinjaValue> { ["name"] = JinjaValue.From("first") }),
            JinjaValue.From(new Dictionary<string, JinjaValue> { ["name"] = JinjaValue.From("second") })
        });
        var flags = JinjaValue.From(new[] { JinjaValue.From(true), JinjaValue.From(false) });
        var template = "{{ values | map('name') | join(',') }}:{{ flags | select | join(',') }}:{{ flags | reject | join(',') }}:{{ 'ok' | decorate }}";
        var parsed = JinjaParser.Parse(new JinjaTemplateSource("collections.sql", template));
        var builtins = JinjaBuiltins.Create().WithFilter("decorate", arguments => JinjaValue.From($"[{arguments[0].Text}]"));

        var result = await JinjaVirtualMachine.ExecuteAsync(JinjaBytecodeCompiler.Compile(parsed.Template), new Dictionary<string, JinjaValue> { ["values"] = values, ["flags"] = flags }, builtins: builtins);

        Assert.Empty(parsed.Diagnostics);
        Assert.Empty(result.Diagnostics);
        Assert.Equal("first,second:True:False:[ok]", result.Output);
        Assert.Throws<JinjaValueException>(() => JinjaBuiltins.Create().InvokeFilter("decorate", [JinjaValue.From("ok")]));
    }
}
