using System.Collections.Immutable;
using DataBuildra.Core;
using DataBuildra.Sdk;

namespace DataBuildra.Planner;

public sealed class NativeExecutionPlanner : IExecutionPlanner
{
    public ValueTask<ExecutionPlan> PlanAsync(
        GraphDefinition graph,
        SelectionRequest selection,
        AdapterCapabilities capabilities,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(selection);
        cancellationToken.ThrowIfCancellationRequested();

        var selected = Select(graph, selection);
        ValidateCapabilities(graph.Nodes.Where(node => selected.Contains(node.Id)), capabilities);
        var nodes = graph.Nodes.Where(node => selected.Contains(node.Id)).ToImmutableArray();
        var parents = SliceIndexes(graph.Parents, selected);
        var children = SliceIndexes(graph.Children, selected);
        var appliedSelectors = selection.Select.Select(static selector => $"select:{selector}")
            .Concat(selection.Exclude.Select(static selector => $"exclude:{selector}"))
            .Append($"dependencies:{selection.DependencyPolicy}")
            .ToImmutableArray();

        return ValueTask.FromResult(new ExecutionPlan(nodes, capabilities)
        {
            Parents = parents,
            Children = children,
            AppliedSelectors = appliedSelectors
        });
    }

    private static HashSet<NodeId> Select(GraphDefinition graph, SelectionRequest request)
    {
        var all = graph.Nodes.Select(static node => node.Id).ToHashSet();
        var selected = request.Select.IsDefaultOrEmpty
            ? new HashSet<NodeId>(all)
            : ResolveAll(graph, request.Select);
        var excluded = ResolveAll(graph, request.Exclude);
        selected.ExceptWith(excluded);
        IncludeIndirectTests(graph, selected, excluded);
        EnsureDependencies(graph, selected, excluded, request.DependencyPolicy);
        return selected;
    }

    private static HashSet<NodeId> ResolveAll(GraphDefinition graph, ImmutableArray<string> selectors)
    {
        var result = new HashSet<NodeId>();
        foreach (var selector in selectors)
            result.UnionWith(ResolveExpression(graph, selector));
        return result;
    }

    private static HashSet<NodeId> ResolveExpression(GraphDefinition graph, string expression)
    {
        HashSet<NodeId>? result = null;
        foreach (var term in expression.Split(',', StringSplitOptions.TrimEntries))
        {
            if (term.Length == 0)
                throw new BuildException($"Invalid selector expression: {expression}");

            var matches = ResolveTerm(graph, term);
            if (matches.Count == 0)
                throw new BuildException($"Selector matched no nodes: {term}");

            if (result is null)
                result = matches;
            else
                result.IntersectWith(matches);
        }

        return result ?? [];
    }

    private static HashSet<NodeId> ResolveTerm(GraphDefinition graph, string term)
    {
        var upstream = term.StartsWith('+');
        var downstream = term.EndsWith('+');
        var selector = term.Trim('+');
        if (selector.Length == 0)
            throw new BuildException($"Invalid selector term: {term}");

        var matches = graph.Nodes.Where(node => Matches(node, selector)).Select(static node => node.Id).ToHashSet();
        if (upstream)
            matches.UnionWith(Traverse(matches, graph.Parents));
        if (downstream)
            matches.UnionWith(Traverse(matches, graph.Children));
        return matches;
    }

    private static bool Matches(CompiledNode node, string selector)
    {
        if (selector.StartsWith("fqn:", StringComparison.OrdinalIgnoreCase))
            return string.Equals(node.Id.Value, selector[4..], StringComparison.OrdinalIgnoreCase);
        if (selector.StartsWith("path:", StringComparison.OrdinalIgnoreCase))
            return string.Equals(node.Path, selector[5..].Replace('\\', '/'), StringComparison.OrdinalIgnoreCase);
        if (selector.StartsWith("tag:", StringComparison.OrdinalIgnoreCase))
            return node.Tags.Contains(selector[4..]);
        if (selector.StartsWith("type:", StringComparison.OrdinalIgnoreCase))
            return Enum.TryParse<NodeKind>(selector[5..], true, out var kind) && node.Id.Kind == kind;
        if (selector.StartsWith("package:", StringComparison.OrdinalIgnoreCase))
            return string.Equals(node.Id.Package, selector[8..], StringComparison.OrdinalIgnoreCase);

        return string.Equals(node.Id.Name, selector, StringComparison.OrdinalIgnoreCase);
    }

    private static HashSet<NodeId> Traverse(
        IEnumerable<NodeId> roots,
        ImmutableDictionary<NodeId, ImmutableArray<NodeId>> index)
    {
        var result = roots.ToHashSet();
        var pending = new Queue<NodeId>(roots.OrderBy(static id => id.Value, StringComparer.Ordinal));
        while (pending.TryDequeue(out var node))
        {
            foreach (var adjacent in index[node].OrderBy(static id => id.Value, StringComparer.Ordinal))
            {
                if (result.Add(adjacent))
                    pending.Enqueue(adjacent);
            }
        }

        return result;
    }

    private static void IncludeIndirectTests(GraphDefinition graph, HashSet<NodeId> selected, HashSet<NodeId> excluded)
    {
        foreach (var test in graph.Nodes.Where(static node => node.Id.Kind == NodeKind.Test))
        {
            var parents = graph.Parents[test.Id];
            if (!excluded.Contains(test.Id) && parents.Length > 0 && parents.All(selected.Contains))
                selected.Add(test.Id);
        }
    }

    private static void EnsureDependencies(
        GraphDefinition graph,
        HashSet<NodeId> selected,
        HashSet<NodeId> excluded,
        DependencySelectionPolicy policy)
    {
        var pending = new Queue<NodeId>(selected.OrderBy(static id => id.Value, StringComparer.Ordinal));
        while (pending.TryDequeue(out var node))
        {
            foreach (var parent in graph.Parents[node])
            {
                if (selected.Contains(parent))
                    continue;
                if (excluded.Contains(parent))
                    throw new BuildException($"Selected node {node.Value} requires excluded dependency: {parent.Value}");
                if (policy == DependencySelectionPolicy.RequireExplicit)
                    throw new BuildException($"Selected node {node.Value} requires unselected dependency: {parent.Value}");

                selected.Add(parent);
                pending.Enqueue(parent);
            }
        }
    }

    private static void ValidateCapabilities(IEnumerable<CompiledNode> nodes, AdapterCapabilities capabilities)
    {
        foreach (var node in nodes)
        {
            foreach (var required in Enum.GetValues<RequiredAdapterCapabilities>().Where(required => required != RequiredAdapterCapabilities.None && node.RequiredCapabilities.HasFlag(required)))
            {
                if (!Supports(capabilities, required))
                    throw new BuildException($"Node {node.Id.Value} requires unavailable adapter capability: {required}");
            }
        }
    }

    private static bool Supports(AdapterCapabilities capabilities, RequiredAdapterCapabilities required) => required switch
    {
        RequiredAdapterCapabilities.Transactions => capabilities.SupportsTransactions,
        RequiredAdapterCapabilities.Cancellation => capabilities.SupportsCancellation,
        RequiredAdapterCapabilities.ReplaceView => capabilities.SupportsReplaceView,
        RequiredAdapterCapabilities.TablePromotion => capabilities.SupportsTablePromotion,
        RequiredAdapterCapabilities.Incremental => capabilities.SupportsIncremental,
        RequiredAdapterCapabilities.Seed => capabilities.SupportsSeed,
        RequiredAdapterCapabilities.Snapshot => capabilities.SupportsSnapshot,
        RequiredAdapterCapabilities.Locks => capabilities.SupportsLocks,
        _ => false
    };

    private static ImmutableDictionary<NodeId, ImmutableArray<NodeId>> SliceIndexes(
        ImmutableDictionary<NodeId, ImmutableArray<NodeId>> indexes,
        HashSet<NodeId> selected) =>
        indexes.Where(pair => selected.Contains(pair.Key)).ToImmutableDictionary(
            static pair => pair.Key,
            pair => pair.Value.Where(selected.Contains).ToImmutableArray());
}
