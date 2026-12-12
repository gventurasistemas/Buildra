using System.Collections.Immutable;
using DataBuildra.Core;
using DataBuildra.Sdk;

namespace DataBuildra.Graph;

public sealed record ModelGraph(
    IReadOnlyList<CompiledModel> Nodes,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Parents,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Children);

public static class DependencyGraph
{
    public static IReadOnlyList<CompiledModel> Sort(IEnumerable<CompiledModel> models) => Build(models).Nodes;

    public static ModelGraph Build(IEnumerable<CompiledModel> models)
    {
        ArgumentNullException.ThrowIfNull(models);
        var index = new Dictionary<string, CompiledModel>(StringComparer.OrdinalIgnoreCase);
        foreach (var model in models)
        {
            if (!index.TryAdd(model.Model.Name, model))
                throw new BuildException($"Duplicate model: {model.Model.Name}");
        }

        var parents = index.Keys.ToDictionary(static name => name, _ => new List<string>(), StringComparer.OrdinalIgnoreCase);
        var children = index.Keys.ToDictionary(static name => name, _ => new List<string>(), StringComparer.OrdinalIgnoreCase);
        foreach (var node in index.Values)
        {
            foreach (var dependency in node.Dependencies.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!index.ContainsKey(dependency))
                    throw new BuildException($"Missing dependency: {dependency}");

                parents[node.Model.Name].Add(dependency);
                children[dependency].Add(node.Model.Name);
            }
        }

        var ordered = TopologicallySort(index, parents, children);
        return new ModelGraph(ordered, Freeze(parents), Freeze(children));
    }

    private static List<CompiledModel> TopologicallySort(
        Dictionary<string, CompiledModel> index,
        IReadOnlyDictionary<string, List<string>> parents,
        Dictionary<string, List<string>> children)
    {
        var degree = parents.ToDictionary(static pair => pair.Key, static pair => pair.Value.Count, StringComparer.OrdinalIgnoreCase);
        var ready = new SortedSet<string>(degree.Where(static pair => pair.Value == 0).Select(static pair => pair.Key), StringComparer.OrdinalIgnoreCase);
        var result = new List<CompiledModel>(index.Count);
        while (ready.Count > 0)
        {
            var name = ready.Min!;
            ready.Remove(name);
            result.Add(index[name]);
            foreach (var child in children[name])
            {
                if (--degree[child] == 0)
                    ready.Add(child);
            }
        }

        if (result.Count != index.Count)
            throw new BuildException($"Dependency cycle: {string.Join(" -> ", FindCycle(children))}");

        return result;
    }

    private static Dictionary<string, IReadOnlyList<string>> Freeze(Dictionary<string, List<string>> index) =>
        index.ToDictionary(
            static pair => pair.Key,
            static pair => (IReadOnlyList<string>)pair.Value.OrderBy(static name => name, StringComparer.OrdinalIgnoreCase).ToArray(),
            StringComparer.OrdinalIgnoreCase);

    private static IReadOnlyList<string> FindCycle(IReadOnlyDictionary<string, List<string>> children)
    {
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var active = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var path = new List<string>();
        foreach (var node in children.Keys.OrderBy(static name => name, StringComparer.OrdinalIgnoreCase))
        {
            var cycle = FindCycle(node, children, visited, active, path);
            if (cycle is not null)
                return cycle;
        }

        return [];
    }

    private static IReadOnlyList<string>? FindCycle(
        string node,
        IReadOnlyDictionary<string, List<string>> children,
        ISet<string> visited,
        ISet<string> active,
        List<string> path)
    {
        if (active.Contains(node))
        {
            var start = path.FindIndex(name => string.Equals(name, node, StringComparison.OrdinalIgnoreCase));
            return path.Skip(start).Append(node).ToArray();
        }

        if (!visited.Add(node))
            return null;

        active.Add(node);
        path.Add(node);
        foreach (var child in children[node].OrderBy(static name => name, StringComparer.OrdinalIgnoreCase))
        {
            var cycle = FindCycle(child, children, visited, active, path);
            if (cycle is not null)
                return cycle;
        }

        path.RemoveAt(path.Count - 1);
        active.Remove(node);
        return null;
    }
}

public sealed class TypedDependencyGraph : IDependencyGraph
{
    public GraphDefinition Build(ImmutableArray<CompiledNode> nodes)
    {
        var index = new Dictionary<NodeId, CompiledNode>();
        foreach (var node in nodes)
        {
            if (node.Id.Kind == NodeKind.Source)
                throw new BuildException($"Source nodes are external and cannot be executable: {node.Id.Value}");
            if (!index.TryAdd(node.Id, node))
                throw new BuildException($"Duplicate node: {node.Id.Value}");
        }

        var parents = index.Keys.ToDictionary(static id => id, _ => ImmutableArray.CreateBuilder<NodeId>());
        var children = index.Keys.ToDictionary(static id => id, _ => ImmutableArray.CreateBuilder<NodeId>());
        foreach (var node in index.Values)
        {
            foreach (var dependency in node.Dependencies.Distinct())
            {
                if (!index.ContainsKey(dependency))
                    throw new BuildException($"Missing dependency: {dependency.Value}");

                parents[node.Id].Add(dependency);
                children[dependency].Add(node.Id);
            }
        }

        var frozenParents = Freeze(parents);
        var frozenChildren = Freeze(children);
        var order = Sort(index, frozenParents, frozenChildren);
        return new GraphDefinition(
            order.Select(id => index[id]).ToImmutableArray(),
            frozenParents,
            frozenChildren);
    }

    private static ImmutableDictionary<NodeId, ImmutableArray<NodeId>> Freeze(
        IReadOnlyDictionary<NodeId, ImmutableArray<NodeId>.Builder> index) =>
        index.ToImmutableDictionary(
            static pair => pair.Key,
            static pair => pair.Value.OrderBy(static id => id.Value, StringComparer.Ordinal).ToImmutableArray());

    private static List<NodeId> Sort(
        Dictionary<NodeId, CompiledNode> index,
        IReadOnlyDictionary<NodeId, ImmutableArray<NodeId>> parents,
        ImmutableDictionary<NodeId, ImmutableArray<NodeId>> children)
    {
        var degree = parents.ToDictionary(static pair => pair.Key, static pair => pair.Value.Length);
        var ready = new SortedSet<NodeId>(NodeIdValueComparer.Instance);
        foreach (var node in degree.Where(static pair => pair.Value == 0).Select(static pair => pair.Key))
            ready.Add(node);

        var result = new List<NodeId>(index.Count);
        while (ready.Count > 0)
        {
            var node = ready.Min!;
            ready.Remove(node);
            result.Add(node);
            foreach (var child in children[node])
            {
                if (--degree[child] == 0)
                    ready.Add(child);
            }
        }

        if (result.Count != index.Count)
            throw new BuildException($"Dependency cycle: {string.Join(" -> ", FindCycle(children).Select(static id => id.Value))}");

        return result;
    }

    private static IReadOnlyList<NodeId> FindCycle(ImmutableDictionary<NodeId, ImmutableArray<NodeId>> children)
    {
        var visited = new HashSet<NodeId>();
        var active = new HashSet<NodeId>();
        var path = new List<NodeId>();
        foreach (var node in children.Keys.OrderBy(static id => id.Value, StringComparer.Ordinal))
        {
            var cycle = FindCycle(node, children, visited, active, path);
            if (cycle is not null)
                return cycle;
        }

        return [];
    }

    private static IReadOnlyList<NodeId>? FindCycle(
        NodeId node,
        ImmutableDictionary<NodeId, ImmutableArray<NodeId>> children,
        ISet<NodeId> visited,
        ISet<NodeId> active,
        List<NodeId> path)
    {
        if (active.Contains(node))
            return path.Skip(path.FindIndex(id => id == node)).Append(node).ToArray();
        if (!visited.Add(node))
            return null;

        active.Add(node);
        path.Add(node);
        foreach (var child in children[node].OrderBy(static id => id.Value, StringComparer.Ordinal))
        {
            var cycle = FindCycle(child, children, visited, active, path);
            if (cycle is not null)
                return cycle;
        }

        path.RemoveAt(path.Count - 1);
        active.Remove(node);
        return null;
    }

    private sealed class NodeIdValueComparer : IComparer<NodeId>
    {
        public static NodeIdValueComparer Instance { get; } = new();
        public int Compare(NodeId? x, NodeId? y) => StringComparer.Ordinal.Compare(x?.Value, y?.Value);
    }
}
