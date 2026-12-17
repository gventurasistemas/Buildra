using System.Diagnostics;
using DataBuildra.Core;

namespace DataBuildra.Engine;

/// <summary>Executes heterogeneous build resources while preserving dependency failure semantics.</summary>
public sealed record BuildActionNode(string Name, IReadOnlyList<string> Dependencies, Func<CancellationToken, Task> Execute)
{
    public string Name { get; } = string.IsNullOrWhiteSpace(Name) ? throw new ArgumentException("A build node name is required.", nameof(Name)) : Name;
    public IReadOnlyList<string> Dependencies { get; } = Dependencies ?? throw new ArgumentNullException(nameof(Dependencies));
    public Func<CancellationToken, Task> Execute { get; } = Execute ?? throw new ArgumentNullException(nameof(Execute));
}

public static class BuildActionEngine
{
    public static async Task<IReadOnlyList<NodeResult>> RunAsync(IEnumerable<BuildActionNode> buildNodes, int maxParallelism, bool failFast, CancellationToken cancellationToken, TimeSpan? nodeTimeout = null)
    {
        ArgumentNullException.ThrowIfNull(buildNodes);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxParallelism, 1);
        var nodes = buildNodes.ToDictionary(node => node.Name, StringComparer.OrdinalIgnoreCase);
        if (nodes.Count == 0) return [];
        foreach (var node in nodes.Values)
            foreach (var dependency in node.Dependencies)
                if (!nodes.ContainsKey(dependency)) throw new BuildException($"Missing build dependency: {dependency}");
        var pending = new SortedSet<string>(nodes.Keys, StringComparer.OrdinalIgnoreCase);
        var results = new Dictionary<string, NodeResult>(StringComparer.OrdinalIgnoreCase);
        var running = new Dictionary<string, Task<NodeResult>>(StringComparer.OrdinalIgnoreCase);
        while (pending.Count > 0 || running.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var blocked = true;
            while (blocked)
            {
                var blockedNames = pending.Where(name => nodes[name].Dependencies.Any(dependency => results.TryGetValue(dependency, out var result) && result.Status is NodeStatus.Failed or NodeStatus.Skipped or NodeStatus.Cancelled)).ToArray();
                blocked = blockedNames.Length > 0;
                foreach (var name in blockedNames)
                {
                    pending.Remove(name);
                    results.Add(name, new NodeResult(name, NodeStatus.Skipped, 0, "Upstream failed"));
                }
            }
            if (failFast && results.Values.Any(result => result.Status == NodeStatus.Failed))
                foreach (var name in pending.ToArray()) { pending.Remove(name); results.Add(name, new NodeResult(name, NodeStatus.Skipped, 0, "Fail-fast")); }
            foreach (var name in pending.Where(name => nodes[name].Dependencies.All(dependency => results.TryGetValue(dependency, out var result) && result.Status == NodeStatus.Success)).ToArray())
            {
                if (running.Count >= maxParallelism) break;
                pending.Remove(name);
                running.Add(name, ExecuteAsync(nodes[name], nodeTimeout, cancellationToken));
            }
            if (running.Count == 0)
            {
                if (pending.Count != 0) throw new BuildException("Build scheduler found nodes without a terminal dependency state.");
                break;
            }
            var completed = await Task.WhenAny(running.Values);
            var pair = running.Single(entry => ReferenceEquals(entry.Value, completed));
            running.Remove(pair.Key);
            results.Add(pair.Key, await completed);
        }
        return nodes.Keys.OrderBy(name => name, StringComparer.OrdinalIgnoreCase).Select(name => results[name]).ToArray();
    }

    private static async Task<NodeResult> ExecuteAsync(BuildActionNode node, TimeSpan? nodeTimeout, CancellationToken cancellationToken)
    {
        var watch = Stopwatch.StartNew();
        using var timeout = nodeTimeout.HasValue ? CancellationTokenSource.CreateLinkedTokenSource(cancellationToken) : null;
        if (nodeTimeout is { } duration) timeout!.CancelAfter(duration);
        var token = timeout?.Token ?? cancellationToken;
        try { await node.Execute(token); return new NodeResult(node.Name, NodeStatus.Success, watch.ElapsedMilliseconds); }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (ArgumentException exception) { return new NodeResult(node.Name, NodeStatus.Failed, watch.ElapsedMilliseconds, $"Invalid execution argument: {exception.Message}"); }
        catch (Exception exception) { return new NodeResult(node.Name, NodeStatus.Failed, watch.ElapsedMilliseconds, exception is BuildException ? exception.Message : exception.GetType().Name); }
    }
}
