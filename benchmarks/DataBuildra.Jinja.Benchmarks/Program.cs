using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;
using DataBuildra.Adapters.Abstractions;
using DataBuildra.Compiler;
using DataBuildra.Core;
using DataBuildra.Engine;
using DataBuildra.Graph;
using DataBuildra.Jinja;

namespace DataBuildra.Jinja.Benchmarks;

public static class Program
{
    public static void Main(string[] args) => BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
}

[MemoryDiagnoser]
public class JinjaEngineBenchmarks
{
    private const string Template = "{% macro label(value) %}[{{ value | upper }}]{% endmacro %}{% for item in 'abc' %}{{ label(item) }}{% endfor %}";
    private readonly JinjaTemplateSource source = new("benchmark.sql", Template);
    private JinjaTemplate template = null!;
    private JinjaBytecode bytecode = null!;

    [GlobalSetup]
    public void Setup()
    {
        template = JinjaParser.Parse(source).Template;
        bytecode = JinjaBytecodeCompiler.Compile(template);
    }

    [Benchmark]
    public JinjaParseResult Parse() => JinjaParser.Parse(source);

    [Benchmark]
    public JinjaBytecode Compile() => JinjaBytecodeCompiler.Compile(template);

    [Benchmark]
    public Task<JinjaVmResult> RenderCold() => JinjaVirtualMachine.ExecuteAsync(JinjaBytecodeCompiler.Compile(JinjaParser.Parse(source).Template));

    [Benchmark]
    public Task<JinjaVmResult> RenderCachedBytecode() => JinjaVirtualMachine.ExecuteAsync(bytecode);
}

[MemoryDiagnoser]
public class EngineBenchmarks
{
    private readonly Project project;
    private readonly IReadOnlyList<CompiledModel> graph;
    private readonly ExecutionEngine engine;
    private readonly IReadOnlyList<IAdapterFactory> emptyFactories = [];

    public EngineBenchmarks()
    {
        var first = new Model("base", "models/base.sql", new Relation("analytics", "base"), Materialization.View, "SELECT 1 AS id", []);
        var second = new Model("summary", "models/summary.sql", new Relation("analytics", "summary"), Materialization.View, "SELECT id FROM {{ ref('base') }}", []);
        project = new Project("benchmark", ".", "duckdb", [first, second], new Dictionary<string, Relation>());
        graph = [new CompiledModel(first, first.Sql, []), new CompiledModel(second, "SELECT id FROM \"analytics\".\"base\"", ["base"])];
        engine = new ExecutionEngine(new NoopAdapter());
    }

    [Benchmark] public IReadOnlyList<CompiledModel> CompileSql() => ModelCompiler.Compile(project, adapterName: "duckdb");
    [Benchmark] public IReadOnlyList<CompiledModel> SortDag() => DependencyGraph.Sort(graph);
    [Benchmark] public Task<IReadOnlyList<NodeResult>> ExecutePlan() => engine.RunAsync(graph, new ExecutionOptions(true, false), default);
    [Benchmark] public AdapterRegistry InitializeComposition() => new(emptyFactories);

    private sealed class NoopAdapter : IDatabaseAdapter
    {
        public Task CheckConnectionAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public Task MaterializeAsync(CompiledModel model, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<long> CountFailuresAsync(Model model, DataTest test, CancellationToken cancellationToken) => Task.FromResult(0L);
    }
}
