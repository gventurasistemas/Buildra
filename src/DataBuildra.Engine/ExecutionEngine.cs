using System.Diagnostics;
using DataBuildra.Adapters.Abstractions;
using DataBuildra.Core;
using DataBuildra.Graph;

namespace DataBuildra.Engine;

public sealed class ExecutionEngine(IDatabaseAdapter adapter)
{
    public int VisitedNodes { get; private set; }
    public int VisitedEdges { get; private set; }
    public Task<IReadOnlyList<NodeResult>> RunAsync(IEnumerable<CompiledModel> models, bool materialize, bool test, CancellationToken cancellationToken) =>
        RunAsync(models, new ExecutionOptions(materialize, test), cancellationToken);

    public async Task<IReadOnlyList<NodeResult>> RunAsync(IEnumerable<CompiledModel> models, ExecutionOptions options, CancellationToken cancellationToken, Func<CompiledModel, CancellationToken, Task<CompiledModel>>? runtimeCompiler = null)
    {
        ArgumentNullException.ThrowIfNull(models);
        ArgumentNullException.ThrowIfNull(options);
        var globalHooks = options.OnRunStart.Count > 0 || options.OnRunEnd.Count > 0
            ? adapter as IHookExecutor ?? throw new BuildException("Adapter does not support hooks.")
            : null;
        if (globalHooks is not null)
            foreach (var hook in options.OnRunStart) await globalHooks.ExecuteHookAsync(hook, cancellationToken);
        var plan = DependencyGraph.Sort(models);
        VisitedNodes = plan.Count;
        VisitedEdges = plan.Sum(node => node.Dependencies.Count);
        var nodes = plan.ToDictionary(static node => node.Model.Name, StringComparer.OrdinalIgnoreCase);
        var remainingParents = nodes.ToDictionary(pair => pair.Key, pair => pair.Value.Dependencies.Count, StringComparer.OrdinalIgnoreCase);
        var children = nodes.Keys.ToDictionary(name => name, _ => new List<string>(), StringComparer.OrdinalIgnoreCase);
        foreach (var node in nodes.Values)
            foreach (var dependency in node.Dependencies)
                children[dependency].Add(node.Model.Name);
        var ready = new SortedSet<string>(remainingParents.Where(pair => pair.Value == 0).Select(pair => pair.Key), StringComparer.OrdinalIgnoreCase);
        var results = new Dictionary<string, NodeResult>(StringComparer.OrdinalIgnoreCase);
        var running = new Dictionary<string, Task<NodeResult>>(StringComparer.OrdinalIgnoreCase);

        while (ready.Count > 0 || running.Count > 0 || results.Count < nodes.Count)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (options.FailFast && results.Values.Any(static result => result.Status == NodeStatus.Failed))
            {
                foreach (var name in ready.ToArray()) { ready.Remove(name); results[name] = new NodeResult(name, NodeStatus.Skipped, 0, "Fail-fast"); }
                foreach (var name in nodes.Keys.Where(name => !results.ContainsKey(name) && !running.ContainsKey(name))) results[name] = new NodeResult(name, NodeStatus.Skipped, 0, "Fail-fast");
            }

            while (ready.Count > 0 && running.Count < options.MaxParallelism)
            {
                var name = ready.Min!;
                ready.Remove(name);
                running.Add(name, ExecuteNodeAsync(nodes[name], options, runtimeCompiler, cancellationToken));
            }

            if (running.Count == 0)
            {
                if (results.Count < nodes.Count)
                    throw new BuildException("Execution scheduler found nodes without a terminal dependency state.");
                break;
            }

            var completed = await Task.WhenAny(running.Values);
            var completedPair = running.Single(pair => ReferenceEquals(pair.Value, completed));
            running.Remove(completedPair.Key);
            var completedResult = await completed;
            results.Add(completedPair.Key, completedResult);
            foreach (var child in children[completedPair.Key])
            {
                if (completedResult.Status != NodeStatus.Success)
                {
                    if (!results.ContainsKey(child) && !running.ContainsKey(child)) results[child] = new NodeResult(child, NodeStatus.Skipped, 0, "Upstream failed");
                    continue;
                }
                if (--remainingParents[child] == 0) ready.Add(child);
            }
        }

        var ordered = plan.Select(node => results[node.Model.Name]).ToArray();
        if (globalHooks is not null)
            foreach (var hook in options.OnRunEnd) await globalHooks.ExecuteHookAsync(hook, cancellationToken);
        return ordered;
    }

    private static bool IsReady(CompiledModel node, Dictionary<string, NodeResult> results) =>
        node.Dependencies.All(dependency => results.TryGetValue(dependency, out var result) && result.Status == NodeStatus.Success);

    private static void MarkBlocked(
        Dictionary<string, CompiledModel> nodes,
        SortedSet<string> pending,
        Dictionary<string, NodeResult> results)
    {
        foreach (var name in pending.Where(name => nodes[name].Dependencies.Any(dependency => results.TryGetValue(dependency, out var result) && result.Status is NodeStatus.Failed or NodeStatus.Skipped or NodeStatus.Cancelled)).ToArray())
        {
            pending.Remove(name);
            results.Add(name, new NodeResult(name, NodeStatus.Skipped, 0, "Upstream failed"));
        }
    }

    private static void MarkPendingAsSkipped(SortedSet<string> pending, Dictionary<string, NodeResult> results, string reason)
    {
        foreach (var name in pending.ToArray())
        {
            pending.Remove(name);
            results.Add(name, new NodeResult(name, NodeStatus.Skipped, 0, reason));
        }
    }

    private async Task<NodeResult> ExecuteNodeAsync(CompiledModel node, ExecutionOptions options, Func<CompiledModel, CancellationToken, Task<CompiledModel>>? runtimeCompiler, CancellationToken cancellationToken)
    {
        var watch = Stopwatch.StartNew();
        using var timeout = options.NodeTimeout is { } duration ? new CancellationTokenSource(duration) : null;
        using var linked = timeout is null ? null : CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        var token = linked?.Token ?? cancellationToken;
        try
        {
            if (options.Materialize && runtimeCompiler is not null)
                node = await runtimeCompiler(node, token);
            if (options.Materialize && (node.Model.PreHooks?.Count ?? 0) > 0)
            {
                if (adapter is not IHookExecutor hooks) throw new BuildException("Adapter does not support hooks.");
                foreach (var hook in node.Model.PreHooks!) await hooks.ExecuteHookAsync(hook, token);
            }
            if (options.Materialize && node.Model.Materialization != Materialization.Ephemeral)
                await adapter.MaterializeAsync(node, token);
            var attempts = 0;
            var quality = QualityOutcome.NotRun;
            if (options.Test)
            {
                quality = QualityOutcome.Passed;
                foreach (var rule in node.Model.Tests)
                {
                    try
                    {
                        var check = await CountFailuresWithRetryAsync(node.Model, rule, options.MaxReadOnlyRetries, token);
                        attempts += check.Attempts;
                        if (check.Failures == 0) continue;
                        if (rule.StoreFailures)
                        {
                            if (!options.AllowStoreFailures) return new NodeResult(node.Model.Name, NodeStatus.Failed, watch.ElapsedMilliseconds, "store_failures requires profile and CLI opt-in", attempts, QualityOutcome.ExecutionError);
                            if (adapter is not IQualityFailureStore store) return new NodeResult(node.Model.Name, NodeStatus.Failed, watch.ElapsedMilliseconds, "Adapter does not support store_failures", attempts, QualityOutcome.ExecutionError);
                            await store.StoreFailuresAsync(node.Model, rule, token);
                        }
                        if (rule.Severity == TestSeverity.Warn) { quality = QualityOutcome.Warning; continue; }
                        return new NodeResult(node.Model.Name, NodeStatus.Failed, watch.ElapsedMilliseconds, $"{rule.Kind}: {check.Failures} violations", attempts, QualityOutcome.Violation);
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception exception)
                    {
                        return new NodeResult(node.Model.Name, NodeStatus.Failed, watch.ElapsedMilliseconds, $"Quality execution failed: {exception.GetType().Name}", attempts, QualityOutcome.ExecutionError);
                    }
                }
            }
            if (options.Materialize && (node.Model.PostHooks?.Count ?? 0) > 0)
            {
                if (adapter is not IHookExecutor hooks) throw new BuildException("Adapter does not support hooks.");
                foreach (var hook in node.Model.PostHooks!) await hooks.ExecuteHookAsync(hook, token);
            }
            return new NodeResult(node.Model.Name, NodeStatus.Success, watch.ElapsedMilliseconds, Attempts: attempts, Quality: quality);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException) when (timeout?.IsCancellationRequested == true)
        {
            return new NodeResult(node.Model.Name, NodeStatus.Failed, watch.ElapsedMilliseconds, "Timeout");
        }
        catch (BuildException exception)
        {
            return new NodeResult(node.Model.Name, NodeStatus.Failed, watch.ElapsedMilliseconds, exception.Message);
        }
        catch (ArgumentException exception)
        {
            return new NodeResult(node.Model.Name, NodeStatus.Failed, watch.ElapsedMilliseconds, $"Invalid execution argument: {exception.Message}");
        }
        catch (Exception exception)
        {
            return new NodeResult(node.Model.Name, NodeStatus.Failed, watch.ElapsedMilliseconds, DescribeExecutionException(exception));
        }
    }

    private static string DescribeExecutionException(Exception exception)
    {
        if (string.Equals(exception.GetType().FullName, "Microsoft.Data.SqlClient.SqlException", StringComparison.Ordinal))
            return $"SQL Server error: {exception.Message}";
        return exception.GetType().Name;
    }

    private async Task<(long Failures, int Attempts)> CountFailuresWithRetryAsync(Model model, DataTest rule, int retries, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return (await adapter.CountFailuresAsync(model, rule, cancellationToken), attempt);
            }
            catch (Exception exception) when (attempt <= retries && adapter is ITransientErrorClassifier classifier && classifier.IsTransient(exception))
            {
            }
        }
    }
}
