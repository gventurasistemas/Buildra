using System.Collections.Immutable;
using DataBuildra.Core;
using DataBuildra.Graph;
using Xunit;

namespace DataBuildra.Tests;

public sealed class GraphTests
{
    [Fact]
    public void BuildsStableModelIndexesForDiamond()
    {
        var graph = DependencyGraph.Build([
            Model("d", "b", "c"), Model("c", "a"), Model("b", "a"), Model("a")]);

        Assert.Equal(["a", "b", "c", "d"], graph.Nodes.Select(static node => node.Model.Name));
        Assert.Equal(["b", "c"], graph.Children["a"]);
        Assert.Equal(["b", "c"], graph.Parents["d"]);
    }

    [Fact]
    public void ReportsReadableCyclePath()
    {
        var exception = Assert.Throws<BuildException>(() => DependencyGraph.Sort([
            Model("a", "b"), Model("b", "c"), Model("c", "a")]));

        Assert.Equal("Dependency cycle: a -> c -> b -> a", exception.Message);
    }

    [Fact]
    public void BuildsTypedGraphWithImmutableIndexes()
    {
        var a = Id("a");
        var b = Id("b");
        var c = Id("c");
        var graph = new TypedDependencyGraph().Build([
            Node(c, a, b), Node(b, a), Node(a)]);

        Assert.Equal([a.Value, b.Value, c.Value], graph.Nodes.Select(static node => node.Id.Value));
        Assert.Equal([b.Value, c.Value], graph.Children[a].Select(static id => id.Value));
        Assert.Equal([a.Value, b.Value], graph.Parents[c].Select(static id => id.Value));
    }

    [Fact]
    public void RejectsExecutableSourceNode()
    {
        var source = new NodeId("demo", NodeKind.Source, "orders");

        var exception = Assert.Throws<BuildException>(() => new TypedDependencyGraph().Build([Node(source)]));

        Assert.Equal("Source nodes are external and cannot be executable: demo.source.orders", exception.Message);
    }

    [Fact]
    public void SortsRandomAcyclicGraphsWithEveryDependencyBeforeItsNode()
    {
        var random = new Random(20261209);
        for (var iteration = 0; iteration < 100; iteration++)
        {
            var count = random.Next(2, 20);
            var nodes = new List<CompiledModel>(count);
            for (var index = 0; index < count; index++)
            {
                var dependencies = Enumerable.Range(0, index)
                    .Where(_ => random.NextDouble() < 0.3)
                    .Select(dependency => $"n{dependency}")
                    .ToArray();
                nodes.Add(Model($"n{index}", dependencies));
            }

            Shuffle(nodes, random);
            var ordered = DependencyGraph.Sort(nodes);
            var positions = ordered.Select(static node => node.Model.Name)
                .Select((name, index) => (name, index))
                .ToDictionary(static item => item.name, static item => item.index, StringComparer.OrdinalIgnoreCase);
            foreach (var node in ordered)
                foreach (var dependency in node.Dependencies)
                    Assert.True(positions[dependency] < positions[node.Model.Name]);
        }
    }

    [Fact]
    public void SortsLinearTenThousandNodeDagDeterministically()
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var nodes = Enumerable.Range(0, 10_000)
            .Select(index => index == 0 ? Model("n0") : Model($"n{index}", $"n{index - 1}"))
            .Reverse()
            .ToArray();
        var ordered = DependencyGraph.Sort(nodes);
        Assert.Equal(10_000, ordered.Count);
        Assert.Equal("n0", ordered[0].Model.Name);
        Assert.Equal("n9999", ordered[^1].Model.Name);
        stopwatch.Stop();
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(2), $"DAG sort took {stopwatch.Elapsed}.");
    }

    private static CompiledModel Model(string name, params string[] dependencies) =>
        new(new Model(name, $"models/{name}.sql", new Relation("analytics", name), Materialization.View, "SELECT 1", []), "SELECT 1", dependencies);

    private static NodeId Id(string name) => new("demo", NodeKind.Model, name);

    private static CompiledNode Node(NodeId id, params NodeId[] dependencies) =>
        new(id, "SELECT 1", dependencies.ToImmutableArray());

    private static void Shuffle(List<CompiledModel> values, Random random)
    {
        for (var index = values.Count - 1; index > 0; index--)
        {
            var next = random.Next(index + 1);
            (values[index], values[next]) = (values[next], values[index]);
        }
    }
}
