using DataBuildra.Compiler;
using DataBuildra.Core;
using System.Collections.Immutable;
using Xunit;

namespace DataBuildra.Tests;

public sealed class TemplateTests
{
    [Fact]
    public void RendersNativeFunctionsAndTracksDependencies()
    {
        var context = Context(variables: new Dictionary<string, string> { ["limit"] = "10" });
        const string template = "SELECT {{ ref('stage') }} AS r, {{ source('raw', 'orders') }} AS s, {{ var('limit', '1') }} AS v, {{ this }} AS t, {{ target }} AS target {{ config(materialized='view') }}";

        var result = NativeTemplateRenderer.Render(template, context);

        Assert.Equal("SELECT [analytics].[stage] AS r, [raw].[orders] AS s, 10 AS v, [analytics].[current] AS t, dev AS target ", result.Sql);
        Assert.Equal("stage", Assert.Single(result.Dependencies));
    }

    [Fact]
    public void EnvironmentVariablesRequireExplicitAllowlist()
    {
        var denied = Assert.Throws<TemplateException>(() => NativeTemplateRenderer.Render("{{ env_var('TOKEN') }}", Context()));
        var allowed = NativeTemplateRenderer.Render("{{ env_var('TOKEN', 'fallback') }}", Context(allowedEnvironmentVariables: new HashSet<string> { "TOKEN" }, environment: _ => null));

        Assert.Equal("Environment variable is not allowed: TOKEN.", denied.Message);
        Assert.Equal("fallback", allowed.Sql);
    }

    [Theory]
    [InlineData("SELECT {{ ref('missing') }}")]
    [InlineData("SELECT {{ ref('stage')")]
    [InlineData("SELECT {% unsupported %}")]
    public void RejectsInvalidTemplatesWithLocation(string template)
    {
        var error = Assert.Throws<TemplateException>(() => NativeTemplateRenderer.Render(template, Context()));

        Assert.Equal("models/current.sql", error.Location.Path);
        Assert.Equal(1, error.Location.Line);
        Assert.True(error.Location.Column > 1);
    }

    [Fact]
    public void EnforcesExpressionLimit()
    {
        var context = Context(limits: new TemplateLimits(maxExpressions: 1));

        var error = Assert.Throws<TemplateException>(() => NativeTemplateRenderer.Render("{{ this }} {{ target }}", context));

        Assert.Equal("Template expression limit exceeded.", error.Message);
    }

    [Fact]
    public void ExpandsAdapterMacroDeterministicallyAsGoldenSql()
    {
        var registry = new MacroRegistry(
        [
            new MacroDefinition("coalesce_value", ["column", "fallback"], "COALESCE({{ arg('column') }}, {{ arg('fallback') }})"),
            new MacroDefinition("coalesce_value", ["column", "fallback"], "ISNULL({{ arg('column') }}, {{ arg('fallback') }})", "sqlserver")
        ]);

        var result = NativeTemplateRenderer.Render("SELECT {{ coalesce_value('amount', '0') }} AS amount", Context(macros: registry, adapter: "sqlserver"));

        Assert.Equal("SELECT ISNULL(amount, 0) AS amount", result.Sql);
        Assert.Equal("coalesce_value", Assert.Single(result.MacroDependencies));
    }

    [Fact]
    public void TracksNestedMacroDependenciesAndRejectsRecursion()
    {
        var registry = new MacroRegistry(
        [
            new MacroDefinition("inner", ["column"], "UPPER({{ arg('column') }})"),
            new MacroDefinition("outer", ["column"], "{{ inner('amount') }}"),
            new MacroDefinition("loop", [], "{{ loop() }}")
        ]);

        var rendered = NativeTemplateRenderer.Render("{{ dispatch('outer', 'ignored') }}", Context(macros: registry));
        var recursive = Assert.Throws<TemplateException>(() => NativeTemplateRenderer.Render("{{ loop() }}", Context(macros: registry, limits: new TemplateLimits(maxMacroDepth: 2))));

        Assert.Equal("UPPER(amount)", rendered.Sql);
        Assert.Equal(["inner", "outer"], rendered.MacroDependencies.OrderBy(name => name));
        Assert.Equal("Macro recursion limit exceeded.", recursive.Message);
    }

    private static TemplateContext Context(IReadOnlyDictionary<string, string>? variables = null, IReadOnlySet<string>? allowedEnvironmentVariables = null, Func<string, string?>? environment = null, TemplateLimits? limits = null, MacroRegistry? macros = null, string adapter = "default") =>
        new(
            "models/current.sql",
            new Relation("analytics", "current"),
            "dev",
            new Dictionary<string, Relation> { ["stage"] = new("analytics", "stage") },
            new Dictionary<string, Relation> { ["raw.orders"] = new("raw", "orders") },
            variables,
            allowedEnvironmentVariables,
            environment,
            limits,
            macros,
            adapter);
}
