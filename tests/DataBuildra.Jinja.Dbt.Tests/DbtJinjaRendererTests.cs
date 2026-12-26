using DataBuildra.Core;
using DataBuildra.Compiler;
using DataBuildra.Jinja;
using DataBuildra.Jinja.Dbt;
using Xunit;

namespace DataBuildra.Jinja.Dbt.Tests;

public sealed class DbtJinjaRendererTests
{
    private static readonly string[] Orders = ["orders"];
    private static readonly string[] RawUsers = ["raw.users"];
    private static readonly string[] Id = ["id"];
    [Fact]
    public async Task ResolvesRelationsTracksDependenciesAndHonorsPhaseAsync()
    {
        var context = Context(DbtJinjaPhase.Parse);
        var result = await DbtJinjaRenderer.RenderAsync("{{ ref('orders') }}|{{ source('raw', 'users') }}|{{ this }}|{{ target.name }}:{{ target.type }}|{{ execute }}", "model.sql", context);

        Assert.True(result.Render.Success);
        Assert.Equal("[analytics].[orders]|[raw].[users]|[analytics].[current]|dev:duckdb|False", result.Render.Output);
        Assert.Equal(Orders, result.ModelDependencies.ToArray());
        Assert.Equal(RawUsers, result.SourceDependencies.ToArray());
    }

    [Fact]
    public async Task ResolvesVariablesAndProtectsEnvironmentSecretsAsync()
    {
        var context = Context(DbtJinjaPhase.Compile, variables: new Dictionary<string, string> { ["limit"] = "10" }, allowed: new HashSet<string> { "SAFE" }, environment: name => name == "SAFE" ? "visible" : "secret");
        var result = await DbtJinjaRenderer.RenderAsync("{{ var('limit', '1') }}|{{ var('missing', '2') }}|{{ env_var('SAFE') }}", "model.sql", context);
        var blocked = await DbtJinjaRenderer.RenderAsync("{{ env_var('SECRET') }}", "model.sql", context);

        Assert.Equal("10|2|visible", result.Render.Output);
        Assert.True(result.Render.Success);
        Assert.False(blocked.Render.Success);
        Assert.Contains(blocked.Render.Diagnostics, diagnostic => diagnostic.Message.Contains("not allowed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task UsesInjectedRelationRendererWithoutCouplingToGenericJinjaAsync()
    {
        var context = Context(DbtJinjaPhase.Execute, render: relation => $"<{relation.Schema}:{relation.Name}>");
        var result = await DbtJinjaRenderer.RenderAsync("{{ ref('orders') }}|{{ this }}|{{ execute }}", "model.sql", context);

        Assert.True(result.Render.Success);
        Assert.Equal("<analytics:orders>|<analytics:current>|True", result.Render.Output);
    }

    [Fact]
    public async Task AppliesInlineConfigurationOverLowerPrecedenceLayersAsync()
    {
        var lower = new DbtJinjaConfigLayer(Materialization.Table, Schema: "warehouse", Alias: "default_name", Enabled: true, Tags: ["base"]);
        var context = Context(DbtJinjaPhase.Compile, layers: [lower]);
        var result = await DbtJinjaRenderer.RenderAsync("{{ config(materialized='incremental', schema='mart', alias='orders_current', incremental_strategy='upsert', unique_key='id', enabled=false, tags='finance', on_schema_change='sync_all_columns') }}select 1", "model.sql", context);

        Assert.True(result.Render.Success);
        var configuration = Assert.IsType<DbtJinjaResolvedConfig>(result.Configuration);
        Assert.Equal(Materialization.Incremental, configuration.Materialization);
        Assert.Equal("mart", configuration.Schema);
        Assert.Equal("orders_current", configuration.Alias);
        Assert.Equal(IncrementalStrategy.Upsert, configuration.IncrementalStrategy);
        Assert.Equal(Id, configuration.UniqueKey.ToArray());
        Assert.False(configuration.Enabled);
        Assert.Contains("base", configuration.Tags);
        Assert.Contains("finance", configuration.Tags);
        Assert.Equal("sync_all_columns", configuration.OnSchemaChange);
    }

    [Fact]
    public void RejectsConfigurationConflictsInsteadOfSilentlyApplyingThem()
    {
        Assert.Throws<BuildException>(() => DbtJinjaConfigResolver.Resolve(new Relation("analytics", "orders"),
            [new DbtJinjaConfigLayer(IncrementalStrategy: IncrementalStrategy.Upsert)]));
        Assert.Throws<BuildException>(() => DbtJinjaConfigResolver.Resolve(new Relation("analytics", "orders"),
            [new DbtJinjaConfigLayer(Materialization.Incremental, IncrementalStrategy: IncrementalStrategy.Upsert)]));
    }

    [Fact]
    public async Task RejectsUnknownInlineConfigurationKeysAsync()
    {
        var result = await DbtJinjaRenderer.RenderAsync("{{ config(unsupported='value') }}select 1", "model.sql", Context(DbtJinjaPhase.Compile));

        Assert.False(result.Render.Success);
        Assert.Contains(result.Render.Diagnostics, diagnostic => diagnostic.Message.Contains("Unsupported config", StringComparison.Ordinal));
    }

    [Fact]
    public void AppliesResolvedMaterializationToTheModelCompilerInput()
    {
        var configuration = DbtJinjaConfigResolver.Resolve(new Relation("analytics", "orders"),
            [new DbtJinjaConfigLayer(Materialization.Table, Schema: "mart", Alias: "orders_table")]);
        var model = new Model("orders", "models/orders.sql", new Relation("analytics", "orders"), Materialization.View, "SELECT 1 AS id", []);
        var applied = configuration.Apply(model);
        var project = new Project("demo", ".", "dev", [applied], new Dictionary<string, Relation>());

        var compiled = Assert.Single(ModelCompiler.Compile(project));
        Assert.Equal(Materialization.Table, compiled.Model.Materialization);
        Assert.Equal("[mart].[orders_table]", compiled.Model.Relation.Sql);
    }

    [Fact]
    public void ResolvesProjectAndInlineRelationsBeforeRenderingCrossModelReferences()
    {
        var baseModel = new Model("base", "models/base.sql", new Relation("analytics", "base"), Materialization.View, "select 1 as id", []);
        var consumer = new Model("consumer", "models/consumer.sql", new Relation("analytics", "consumer"), Materialization.View,
            "{{ config(alias='consumer_current') }}select '{{ this }}' as self_relation from {{ ref('base') }}", []);
        var project = new Project("demo", ".", "dev", [baseModel, consumer], new Dictionary<string, Relation>());
        var options = new DbtJinjaCompilationOptions(modelConfigurationLayers: new Dictionary<string, IReadOnlyList<DbtJinjaConfigLayer>>
        {
            ["base"] = [new DbtJinjaConfigLayer(Materialization.Table, Schema: "mart", Alias: "base_current")],
            ["consumer"] = [new DbtJinjaConfigLayer(Materialization.Table, Schema: "mart")]
        });

        var compiled = ModelCompiler.Compile(project, adapterName: "duckdb", compilation: options).ToDictionary(model => model.Model.Name, StringComparer.Ordinal);

        Assert.Equal(new Relation("mart", "base_current"), compiled["base"].Model.Relation);
        Assert.Equal(new Relation("mart", "consumer_current"), compiled["consumer"].Model.Relation);
        Assert.Contains("\"mart\".\"base_current\"", compiled["consumer"].Sql, StringComparison.Ordinal);
        Assert.Contains("\"mart\".\"consumer_current\"", compiled["consumer"].Sql, StringComparison.Ordinal);
        Assert.Equal(Materialization.Table, compiled["consumer"].Model.Materialization);
    }

    [Fact]
    public async Task ImportsNamespacedPackageMacrosThroughTheDbtLayerAsync()
    {
        var registry = new DbtMacroRegistry(
        [
            new DbtMacroTemplate("project", "format", "{% macro format(value) %}PROJECT {{ value }}{% endmacro %}"),
            new DbtMacroTemplate("package_a", "format", "{% macro format(value) %}PACKAGE {{ value }}{% endmacro %}")
        ]);

        var result = await DbtJinjaRenderer.RenderAsync("{% from 'package_a/format.sql' import format %}{{ format('value') }}", "model.sql", Context(DbtJinjaPhase.Compile), loader: registry.CreateLoader());

        Assert.True(result.Render.Success);
        Assert.Equal("PACKAGE value", result.Render.Output);
        Assert.True(registry.TryResolve("project", "format", "duckdb", out var project));
        Assert.Equal("project", project.Package);
    }

    [Fact]
    public async Task DispatchesAnAdapterSpecificMacroAsACallableAsync()
    {
        var registry = new DbtMacroRegistry(
        [
            new DbtMacroTemplate("project", "format", "{% macro format(value) %}GENERIC {{ value }}{% endmacro %}"),
            new DbtMacroTemplate("project", "format", "{% macro format(value) %}DUCK {{ value }}{% endmacro %}", "duckdb")
        ]);

        var result = await DbtJinjaRenderer.RenderAsync("{{ adapter.dispatch('format')('amount') }}", "model.sql", Context(DbtJinjaPhase.Compile, macros: registry));

        Assert.True(result.Render.Success);
        Assert.Equal("DUCK amount", result.Render.Output);
    }

    [Fact]
    public async Task KeepsProjectAndPackageDispatchIsolatedAndRejectsConflictsAsync()
    {
        var registry = new DbtMacroRegistry(
        [
            new DbtMacroTemplate("project", "format", "{% macro format(value) %}PROJECT {{ value }}{% endmacro %}"),
            new DbtMacroTemplate("package_a", "format", "{% macro format(value) %}PACKAGE {{ value }}{% endmacro %}")
        ]);

        var result = await DbtJinjaRenderer.RenderAsync("{{ adapter.dispatch('format')('x') }}|{{ adapter.dispatch('format', 'package_a')('x') }}", "model.sql", Context(DbtJinjaPhase.Compile, macros: registry));

        Assert.True(result.Render.Success);
        Assert.Equal("PROJECT x|PACKAGE x", result.Render.Output);
        Assert.Throws<ArgumentException>(() => new DbtMacroRegistry([
            new DbtMacroTemplate("project", "format", "{% macro format() %}a{% endmacro %}"),
            new DbtMacroTemplate("project", "format", "{% macro format() %}b{% endmacro %}") ]));
    }

    [Fact]
    public async Task CapturesLogAndMakesExceptionsExplicitAsync()
    {
        var logs = new List<(string Message, bool Info)>();
        var context = Context(DbtJinjaPhase.Compile, log: (message, info) => logs.Add((message, info)));

        var logged = await DbtJinjaRenderer.RenderAsync("{{ log('visible', false) }}{{ exceptions.warn('careful') }}", "model.sql", context);
        var failed = await DbtJinjaRenderer.RenderAsync("{{ exceptions.raise_compiler_error('stop') }}", "model.sql", context);

        Assert.True(logged.Render.Success);
        Assert.Empty(logged.Render.Output);
        Assert.Equal([("visible", false), ("careful", false)], logs);
        Assert.False(failed.Render.Success);
        Assert.Contains(failed.Render.Diagnostics, diagnostic => diagnostic.Code == "DBT4001" && diagnostic.Message == "stop");
    }

    [Fact]
    public async Task ReturnsTypedValueAndStopsOnlyTheActiveMacroAsync()
    {
        var result = await DbtJinjaRenderer.RenderAsync("{% macro answer() %}discarded{{ return(7) }}also_discarded{% endmacro %}{% set value = answer() %}{{ value + 1 }}", "model.sql", Context(DbtJinjaPhase.Compile));

        Assert.True(result.Render.Success);
        Assert.Equal("8", result.Render.Output);
    }

    [Fact]
    public async Task CalculatesIsIncrementalFromRuntimeStateAsync()
    {
        var models = new Dictionary<string, Relation> { ["orders"] = new("analytics", "orders") };
        var sources = new Dictionary<string, Relation>();
        var firstLoad = new DbtJinjaContext(DbtJinjaPhase.Execute, new Relation("analytics", "orders"), new DbtJinjaTarget("dev", "duckdb"), models, sources, currentMaterialization: Materialization.Incremental, currentRelationExists: false);
        var secondLoad = new DbtJinjaContext(DbtJinjaPhase.Execute, new Relation("analytics", "orders"), new DbtJinjaTarget("dev", "duckdb"), models, sources, currentMaterialization: Materialization.Incremental, currentRelationExists: true);
        var refresh = new DbtJinjaContext(DbtJinjaPhase.Execute, new Relation("analytics", "orders"), new DbtJinjaTarget("dev", "duckdb"), models, sources, currentMaterialization: Materialization.Incremental, currentRelationExists: true, fullRefresh: true);

        Assert.Equal("False", (await DbtJinjaRenderer.RenderAsync("{{ is_incremental() }}", "model.sql", firstLoad)).Render.Output);
        Assert.Equal("True", (await DbtJinjaRenderer.RenderAsync("{{ is_incremental() }}", "model.sql", secondLoad)).Render.Output);
        Assert.Equal("False", (await DbtJinjaRenderer.RenderAsync("{{ is_incremental() }}", "model.sql", refresh)).Render.Output);
    }

    [Fact]
    public async Task RunsQueriesOnlyDuringExecutionAsync()
    {
        var models = new Dictionary<string, Relation>();
        var sources = new Dictionary<string, Relation>();
        var executed = new DbtJinjaContext(DbtJinjaPhase.Execute, new Relation("analytics", "orders"), new DbtJinjaTarget("dev", "duckdb"), models, sources, runQuery: (sql, token) => Task.FromResult(JinjaValue.From(sql == "select 7" ? 7L : 0L)));
        var compiled = new DbtJinjaContext(DbtJinjaPhase.Compile, new Relation("analytics", "orders"), new DbtJinjaTarget("dev", "duckdb"), models, sources, runQuery: (_, _) => Task.FromResult(JinjaValue.From(1L)));

        var result = await DbtJinjaRenderer.RenderAsync("{{ run_query('select 7') }}", "model.sql", executed);
        var blocked = await DbtJinjaRenderer.RenderAsync("{{ run_query('select 7') }}", "model.sql", compiled);

        Assert.True(result.Render.Success);
        Assert.Equal("7", result.Render.Output);
        Assert.False(blocked.Render.Success);
        Assert.Contains(blocked.Render.Diagnostics, diagnostic => diagnostic.Message.Contains("only available", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ExecutesStatementBodyOnlyDuringExecutionAsync()
    {
        var models = new Dictionary<string, Relation>();
        var sources = new Dictionary<string, Relation>();
        var commands = new List<string>();
        var context = new DbtJinjaContext(DbtJinjaPhase.Execute, new Relation("analytics", "orders"), new DbtJinjaTarget("dev", "duckdb"), models, sources, variables: new Dictionary<string, string> { ["id"] = "7" }, runQuery: (sql, _) => { commands.Add(sql); return Task.FromResult(JinjaValue.None); });

        var result = await DbtJinjaRenderer.RenderAsync("{% statement check %}select {{ var('id') }}{% endstatement %}select 1", "model.sql", context);

        Assert.True(result.Render.Success);
        Assert.Equal("select 1", result.Render.Output);
        Assert.Equal("select 7", Assert.Single(commands));
    }

    private static DbtJinjaContext Context(DbtJinjaPhase phase, IReadOnlyDictionary<string, string>? variables = null, IReadOnlySet<string>? allowed = null, Func<string, string?>? environment = null, Func<Relation, string>? render = null, IReadOnlyList<DbtJinjaConfigLayer>? layers = null, DbtMacroRegistry? macros = null, Action<string, bool>? log = null) =>
        new(phase, new Relation("analytics", "current"), new DbtJinjaTarget("dev", "duckdb"),
            new Dictionary<string, Relation> { ["orders"] = new("analytics", "orders") },
            new Dictionary<string, Relation> { ["raw.users"] = new("raw", "users") }, variables, allowed, environment, render, layers, macros, log);
}
