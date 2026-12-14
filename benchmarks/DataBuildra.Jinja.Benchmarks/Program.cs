using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;
using DataBuildra.Jinja;

namespace DataBuildra.Jinja.Benchmarks;

public static class Program
{
    public static void Main(string[] args) => BenchmarkRunner.Run<JinjaEngineBenchmarks>(args: args);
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
