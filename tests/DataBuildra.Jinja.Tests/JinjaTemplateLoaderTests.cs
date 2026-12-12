using DataBuildra.Jinja;
using Xunit;

namespace DataBuildra.Jinja.Tests;

public sealed class JinjaTemplateLoaderTests
{
    [Fact]
    public async Task ResolvesAllowlistedTemplatesAndRelativeNamesWithoutFilesystemAccessAsync()
    {
        var loader = new JinjaInMemoryTemplateLoader([
            new JinjaTemplateSource("layouts/base.sql", "base"),
            new JinjaTemplateSource("pages/detail.sql", "detail")]);

        var direct = await loader.TryLoadAsync("layouts/base.sql", CancellationToken.None);
        var relative = await loader.TryLoadRelativeAsync("../layouts/base.sql", "pages/detail.sql", CancellationToken.None);

        Assert.Equal("base", direct!.Content);
        Assert.Equal("layouts/base.sql", relative!.Name);
    }

    [Theory]
    [InlineData("../secret.sql")]
    [InlineData("C:/secret.sql")]
    [InlineData("\\\\server\\secret.sql")]
    public async Task RejectsTraversalAndAbsoluteTemplateNamesAsync(string name)
    {
        var loader = new JinjaInMemoryTemplateLoader([new JinjaTemplateSource("safe.sql", "safe")]);
        await Assert.ThrowsAsync<JinjaValueException>(async () => await loader.TryLoadAsync(name, CancellationToken.None));
    }

    [Fact]
    public async Task RendersRelativeIncludesWithContextAndRejectsDependencyCyclesAsync()
    {
        var loader = new JinjaInMemoryTemplateLoader([
            new JinjaTemplateSource("pages/detail.sql", "before {% include '../partials/value.sql' %} after"),
            new JinjaTemplateSource("partials/value.sql", "{{ value }}")]);

        var result = await JinjaVirtualMachine.RenderAsync(new JinjaTemplateSource("pages/detail.sql", "before {% include '../partials/value.sql' %} after"), loader, new Dictionary<string, JinjaValue> { ["value"] = JinjaValue.From("included") });

        Assert.Empty(result.Diagnostics);
        Assert.Equal("before included after", result.Output);

        var cyclic = new JinjaInMemoryTemplateLoader([
            new JinjaTemplateSource("a.sql", "{% include 'b.sql' %}"),
            new JinjaTemplateSource("b.sql", "{% include 'a.sql' %}")]);
        var failure = await JinjaVirtualMachine.RenderAsync(new JinjaTemplateSource("a.sql", "{% include 'b.sql' %}"), cyclic);
        Assert.Contains(failure.Diagnostics, diagnostic => diagnostic.Message.Contains("cycle", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task RejectsTraversalBeforeCallingCustomLoaderAsync()
    {
        var loader = new RecordingLoader();
        var result = await JinjaVirtualMachine.RenderAsync(new JinjaTemplateSource("root.sql", "{% include '../secret' %}"), loader);
        Assert.False(result.Success);
        Assert.False(loader.Called);
    }

    private sealed class RecordingLoader : IJinjaTemplateLoader
    {
        public bool Called { get; private set; }
        public ValueTask<JinjaTemplateSource?> TryLoadAsync(string name, CancellationToken cancellationToken)
        {
            Called = true;
            return ValueTask.FromResult<JinjaTemplateSource?>(new JinjaTemplateSource(name, "secret"));
        }
    }

    [Fact]
    public async Task RendersInheritedBlocksAndDetectsInheritanceCyclesAsync()
    {
        var loader = new JinjaInMemoryTemplateLoader([
            new JinjaTemplateSource("base", "A{% block content %}base{% endblock %}Z"),
            new JinjaTemplateSource("middle", "{% extends 'base' %}{% block content %}middle{% endblock %}"),
            new JinjaTemplateSource("child", "{% extends 'middle' %}{% block content %}child{% endblock %}"),
            new JinjaTemplateSource("cycle", "{% extends 'cycle' %}")]);
        var child = await loader.TryLoadAsync("child", CancellationToken.None);
        var result = await JinjaVirtualMachine.RenderAsync(child!, loader);
        Assert.Empty(result.Diagnostics);
        Assert.Equal("AchildZ", result.Output);
        var cycle = await loader.TryLoadAsync("cycle", CancellationToken.None);
        var failure = await JinjaVirtualMachine.RenderAsync(cycle!, loader);
        Assert.False(failure.Success);
        Assert.Contains(failure.Diagnostics, diagnostic => diagnostic.Message.Contains("cycle", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ImportsMacrosByNamespaceAndAliasAsync()
    {
        var loader = new JinjaInMemoryTemplateLoader([new JinjaTemplateSource("lib", "{% macro greet(name) %}Hello {{ name }}{% endmacro %}")]);
        var source = new JinjaTemplateSource("main", "{% import 'lib' as tools %}{% from 'lib' import greet as hello %}{{ tools.greet('Ada') }}|{{ hello('Lin') }}");
        var result = await JinjaVirtualMachine.RenderAsync(source, loader);
        Assert.Empty(result.Diagnostics);
        Assert.Equal("Hello Ada|Hello Lin", result.Output);
    }

    [Fact]
    public async Task IncludesTemplateWithInheritanceAndRejectsMixedCycleAsync()
    {
        var loader = new JinjaInMemoryTemplateLoader([
            new JinjaTemplateSource("base", "A{% block body %}base{% endblock %}Z"),
            new JinjaTemplateSource("child", "{% extends 'base' %}{% block body %}child{% endblock %}"),
            new JinjaTemplateSource("loop", "{% extends 'base2' %}"),
            new JinjaTemplateSource("base2", "{% include 'loop' %}")]);
        var rendered = await JinjaVirtualMachine.RenderAsync(new JinjaTemplateSource("main", "{% include 'child' %}"), loader);
        Assert.True(rendered.Success);
        Assert.Equal("AchildZ", rendered.Output);
        var cyclic = await JinjaVirtualMachine.RenderAsync(new JinjaTemplateSource("main", "{% include 'loop' %}"), loader);
        Assert.False(cyclic.Success);
        Assert.Contains(cyclic.Diagnostics, diagnostic => diagnostic.Message.Contains("cycle", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task RejectsParentTraversalBeforeCallingLoaderAsync()
    {
        var loader = new RecordingLoader();
        var result = await JinjaVirtualMachine.RenderAsync(new JinjaTemplateSource("main", "{% extends '../secret' %}"), loader);
        Assert.False(result.Success);
        Assert.False(loader.Called);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Message.Contains("traversal", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ImportedMacroDoesNotReadCallerLocalAssignmentsAsync()
    {
        var loader = new JinjaInMemoryTemplateLoader([new JinjaTemplateSource("lib", "{% macro show() %}{{ secret }}{% endmacro %}")]);
        var source = new JinjaTemplateSource("main", "{% set secret = 'caller-only' %}{% import 'lib' as lib %}{{ lib.show() }}");
        var result = await JinjaVirtualMachine.RenderAsync(source, loader);
        Assert.DoesNotContain("caller-only", result.Output, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("{% import '../secret' as lib %}")]
    [InlineData("{% from '../secret' import read %}")]
    public async Task RejectsImportTraversalBeforeCallingLoaderAsync(string source)
    {
        var loader = new RecordingLoader();
        var result = await JinjaVirtualMachine.RenderAsync(new JinjaTemplateSource("main", source), loader);
        Assert.False(result.Success);
        Assert.False(loader.Called);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Message.Contains("traversal", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task RejectsDuplicateBlocksInsteadOfSilentlyDiscardingOneAsync()
    {
        var loader = new JinjaInMemoryTemplateLoader([]);
        var source = new JinjaTemplateSource("duplicate", "{% block item %}one{% endblock %}{% block item %}two{% endblock %}");
        var result = await JinjaVirtualMachine.RenderAsync(source, loader);
        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Message.Contains("Duplicate block", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RejectsUnsafeRootTemplateNameWithDiagnosticAsync()
    {
        var loader = new RecordingLoader();
        var result = await JinjaVirtualMachine.RenderAsync(new JinjaTemplateSource("../secret", "text"), loader);
        Assert.False(result.Success);
        Assert.False(loader.Called);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Message.Contains("traversal", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ImportedModuleInitializationDoesNotSilentlyDisappearAsync()
    {
        var loader = new JinjaInMemoryTemplateLoader([new JinjaTemplateSource("lib", "{% include 'missing' %}{% macro greet() %}hello{% endmacro %}")]);
        var result = await JinjaVirtualMachine.RenderAsync(new JinjaTemplateSource("main", "{% import 'lib' as lib %}{{ lib.greet() }}"), loader);
        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Message.Contains("initialization", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ImportedMacroUsesItsOwnLiteralModuleAssignmentAsync()
    {
        var loader = new JinjaInMemoryTemplateLoader([new JinjaTemplateSource("lib", "{% set greeting = 'hello' %}{% macro greet() %}{{ greeting }}{% endmacro %}")]);
        var result = await JinjaVirtualMachine.RenderAsync(new JinjaTemplateSource("main", "{% set greeting = 'wrong' %}{% import 'lib' as lib %}{{ lib.greet() }}"), loader);
        Assert.Empty(result.Diagnostics);
        Assert.Equal("hello", result.Output);
    }

    [Fact]
    public async Task ImportedModuleEvaluatesAssignmentsInOrderAsync()
    {
        var loader = new JinjaInMemoryTemplateLoader([new JinjaTemplateSource("lib", "{% set a = 2 %}{% set b = a + 3 %}{% macro result() %}{{ b }}{% endmacro %}")]);
        var result = await JinjaVirtualMachine.RenderAsync(new JinjaTemplateSource("main", "{% import 'lib' as lib %}{{ lib.result() }}"), loader);
        Assert.Empty(result.Diagnostics);
        Assert.Equal("5", result.Output);
    }

    [Fact]
    public async Task ImportedModuleInitializationFailureIsNotReportedAsSuccessAsync()
    {
        var loader = new JinjaInMemoryTemplateLoader([new JinjaTemplateSource("lib", "{% set value = missing + 1 %}{% macro result() %}{{ value }}{% endmacro %}")]);
        var result = await JinjaVirtualMachine.RenderAsync(new JinjaTemplateSource("main", "{% import 'lib' as lib %}{{ lib.result() }}"), loader);
        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Message.Contains("missing", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ImportedModuleAssignmentCanInvokeItsOwnMacroAsync()
    {
        var loader = new JinjaInMemoryTemplateLoader([new JinjaTemplateSource("lib", "{% macro make() %}hello{% endmacro %}{% set value = make() %}{% macro result() %}{{ value }}{% endmacro %}")]);
        var result = await JinjaVirtualMachine.RenderAsync(new JinjaTemplateSource("main", "{% import 'lib' as lib %}{{ lib.result() }}"), loader);
        Assert.Empty(result.Diagnostics);
        Assert.Equal("hello", result.Output);
    }

    [Fact]
    public async Task ImportedModuleCanImportAndUseAnotherModuleAsync()
    {
        var loader = new JinjaInMemoryTemplateLoader([
            new JinjaTemplateSource("formatters", "{% macro bracket(value) %}[{{ value }}]{% endmacro %}"),
            new JinjaTemplateSource("presentation", "{% import 'formatters' as fmt %}{% macro show(value) %}{{ fmt.bracket(value) }}{% endmacro %}")]);

        var result = await JinjaVirtualMachine.RenderAsync(
            new JinjaTemplateSource("main", "{% import 'presentation' as presentation %}{{ presentation.show('nested') }}"), loader);

        Assert.Empty(result.Diagnostics);
        Assert.Equal("[nested]", result.Output);
    }

    [Fact]
    public async Task RejectsNestedImportCycleAsync()
    {
        var loader = new JinjaInMemoryTemplateLoader([
            new JinjaTemplateSource("a", "{% import 'b' as b %}{% macro value() %}a{% endmacro %}"),
            new JinjaTemplateSource("b", "{% import 'a' as a %}{% macro value() %}b{% endmacro %}")]);

        var result = await JinjaVirtualMachine.RenderAsync(
            new JinjaTemplateSource("main", "{% import 'a' as a %}{{ a.value() }}"), loader);

        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Message.Contains("cycle", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task NestedImportAliasesAreIsolatedPerModuleAsync()
    {
        var loader = new JinjaInMemoryTemplateLoader([
            new JinjaTemplateSource("format-a", "{% macro render() %}A{% endmacro %}"),
            new JinjaTemplateSource("format-b", "{% macro render() %}B{% endmacro %}"),
            new JinjaTemplateSource("a", "{% import 'format-a' as fmt %}{% macro show() %}{{ fmt.render() }}{% endmacro %}"),
            new JinjaTemplateSource("b", "{% import 'format-b' as fmt %}{% macro show() %}{{ fmt.render() }}{% endmacro %}")]);

        var result = await JinjaVirtualMachine.RenderAsync(
            new JinjaTemplateSource("main", "{% import 'a' as a %}{% import 'b' as b %}{{ a.show() }}{{ b.show() }}"), loader);

        Assert.Empty(result.Diagnostics);
        Assert.Equal("AB", result.Output);
    }

    [Fact]
    public async Task MacroAndCallerResolveRelativeIncludesFromTheirTemplateAsync()
    {
        var loader = new JinjaInMemoryTemplateLoader([new JinjaTemplateSource("dir/part", "piece")]);
        var source = new JinjaTemplateSource("dir/main", "{% macro wrap() %}[{% include 'part' %}:{{ caller() }}]{% endmacro %}{% call wrap() %}{% include 'part' %}{% endcall %}");
        var result = await JinjaVirtualMachine.RenderAsync(source, loader);
        Assert.Empty(result.Diagnostics);
        Assert.Equal("[piece:piece]", result.Output);
    }

    [Fact]
    public async Task ImportedMacroResolvesIncludeRelativeToDefiningTemplateAsync()
    {
        var loader = new JinjaInMemoryTemplateLoader([
            new JinjaTemplateSource("lib/macros", "{% macro render() %}{% include 'part' %}{% endmacro %}"),
            new JinjaTemplateSource("lib/part", "correct"),
            new JinjaTemplateSource("pages/part", "wrong")]);
        var source = new JinjaTemplateSource("pages/main", "{% import '../lib/macros' as lib %}{{ lib.render() }}");
        var result = await JinjaVirtualMachine.RenderAsync(source, loader);
        Assert.Empty(result.Diagnostics);
        Assert.Equal("correct", result.Output);
    }

    [Fact]
    public async Task RejectsDirectImportCycleWithoutExecutingImportedTemplateAsync()
    {
        var source = new JinjaTemplateSource("main", "{% import 'main' as selfref %}");
        var loader = new JinjaInMemoryTemplateLoader([source]);
        var result = await JinjaVirtualMachine.RenderAsync(source, loader);
        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Message.Contains("cycle", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task LimitsAcyclicTemplateCompositionDepthAsync()
    {
        var loader = new JinjaInMemoryTemplateLoader([
            new JinjaTemplateSource("one", "{% include 'two' %}"),
            new JinjaTemplateSource("two", "{% extends 'three' %}"),
            new JinjaTemplateSource("three", "done")]);
        var root = await loader.TryLoadAsync("one", CancellationToken.None);
        var result = await JinjaVirtualMachine.RenderAsync(root!, loader, limits: new JinjaExecutionLimits(maxTemplateDepth: 2));
        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Message.Contains("composition depth", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task RejectsCycleThroughImportedMacroAndIncludeAsync()
    {
        var root = new JinjaTemplateSource("main", "{% import 'lib' as lib %}{{ lib.render() }}");
        var loader = new JinjaInMemoryTemplateLoader([root, new JinjaTemplateSource("lib", "{% macro render() %}{% include 'main' %}{% endmacro %}")]);
        var result = await JinjaVirtualMachine.RenderAsync(root, loader);
        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Message.Contains("cycle", StringComparison.OrdinalIgnoreCase));
    }
}
