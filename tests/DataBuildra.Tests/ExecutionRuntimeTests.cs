using System.Collections.Concurrent;
using DataBuildra.Adapters.Abstractions;
using DataBuildra.Core;
using DataBuildra.Engine;
using Xunit;

namespace DataBuildra.Tests;

public sealed class ExecutionRuntimeTests
{
    [Fact]
    public async Task RespectsParallelismLimitWhileRunningIndependentNodes()
    {
        var adapter = new RuntimeAdapter { Delay = TimeSpan.FromMilliseconds(40) };
        var nodes = new[] { Node("a"), Node("b"), Node("c"), Node("d") };

        var results = await new ExecutionEngine(adapter).RunAsync(nodes, new ExecutionOptions(true, false, maxParallelism: 2), default);

        Assert.All(results, result => Assert.Equal(NodeStatus.Success, result.Status));
        Assert.Equal(2, adapter.MaximumActive);
    }

    [Fact]
    public async Task FailureBlocksDescendantsWhileIndependentNodeCompletes()
    {
        var adapter = new RuntimeAdapter { Fail = "a" };
        var nodes = new[] { Node("a"), Node("b", "a"), Node("c") };

        var results = await new ExecutionEngine(adapter).RunAsync(nodes, new ExecutionOptions(true, false, maxParallelism: 2), default);

        Assert.Equal(NodeStatus.Failed, results.Single(result => result.Name == "a").Status);
        Assert.Equal(NodeStatus.Skipped, results.Single(result => result.Name == "b").Status);
        Assert.Equal(NodeStatus.Success, results.Single(result => result.Name == "c").Status);
    }

    [Fact]
    public async Task FailFastPreventsDispatchOfPendingIndependentNode()
    {
        var adapter = new RuntimeAdapter { Fail = "a" };
        var results = await new ExecutionEngine(adapter).RunAsync([Node("a"), Node("b")], new ExecutionOptions(true, false, failFast: true), default);

        Assert.Equal(NodeStatus.Failed, results[0].Status);
        Assert.Equal(NodeStatus.Skipped, results[1].Status);
        Assert.DoesNotContain("b", adapter.Executed);
    }

    [Fact]
    public async Task TimeoutFailsNodeAndPreventsDescendantDispatch()
    {
        var adapter = new RuntimeAdapter { Delay = TimeSpan.FromSeconds(1) };
        var results = await new ExecutionEngine(adapter).RunAsync([Node("a"), Node("b", "a")], new ExecutionOptions(true, false, nodeTimeout: TimeSpan.FromMilliseconds(20)), default);

        Assert.Equal("Timeout", results[0].Error);
        Assert.Equal(NodeStatus.Skipped, results[1].Status);
    }

    [Fact]
    public async Task CancellationStopsSchedulerBeforeDispatchingRemainingNodes()
    {
        using var cancellation = new CancellationTokenSource();
        var adapter = new RuntimeAdapter { Delay = TimeSpan.FromMilliseconds(100) };
        var task = new ExecutionEngine(adapter).RunAsync([Node("a"), Node("b"), Node("c")], new ExecutionOptions(true, false, maxParallelism: 1), cancellation.Token);
        await Task.Delay(10);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        Assert.Single(adapter.Executed);
    }

    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(4)] [InlineData(8)] [InlineData(16)]
    public async Task NeverExceedsConfiguredWorkerQuota(int workers)
    {
        var adapter = new RuntimeAdapter { Delay = TimeSpan.FromMilliseconds(5) };
        var nodes = Enumerable.Range(0, 32).Select(index => Node($"n{index}")).ToArray();
        var results = await new ExecutionEngine(adapter).RunAsync(nodes, new ExecutionOptions(true, false, maxParallelism: workers), default);
        Assert.All(results, result => Assert.Equal(NodeStatus.Success, result.Status));
        Assert.InRange(adapter.MaximumActive, 1, workers);
    }

    [Fact]
    public async Task RecordsConcurrencyThroughputAndAllocationBaseline()
    {
        var adapter = new RuntimeAdapter { Delay = TimeSpan.FromMilliseconds(2) };
        var nodes = Enumerable.Range(0, 64).Select(index => Node($"m{index}")).ToArray();
        var before = GC.GetAllocatedBytesForCurrentThread();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var results = await new ExecutionEngine(adapter).RunAsync(nodes, new ExecutionOptions(true, false, maxParallelism: 16), default);
        watch.Stop();
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.All(results, result => Assert.Equal(NodeStatus.Success, result.Status));
        Console.WriteLine($"P41.10 baseline nodes={nodes.Length} workers=16 elapsed_ms={watch.Elapsed.TotalMilliseconds:F2} throughput_nodes_per_s={nodes.Length / watch.Elapsed.TotalSeconds:F2} allocated_bytes={allocated}");
    }

    [Fact]
    public async Task RetriesOnlyTransientReadOnlyQualityChecks()
    {
        var adapter = new RuntimeAdapter { TransientChecksRemaining = 1 };
        var model = new Model("a", "models/a.sql", new Relation("analytics", "a"), Materialization.View, "SELECT 1", [new DataTest("id", "not_null")]);
        var node = new CompiledModel(model, "SELECT 1", []);

        var result = Assert.Single(await new ExecutionEngine(adapter).RunAsync([node], new ExecutionOptions(false, true, maxReadOnlyRetries: 1), default));

        Assert.Equal(NodeStatus.Success, result.Status);
        Assert.Equal(2, result.Attempts);
        Assert.Empty(adapter.Executed);
    }

    private static CompiledModel Node(string name, params string[] dependencies) =>
        new(new Model(name, $"models/{name}.sql", new Relation("analytics", name), Materialization.View, "SELECT 1", []), "SELECT 1", dependencies);

    private sealed class RuntimeAdapter : IDatabaseAdapter, ITransientErrorClassifier
    {
        private int _active;
        public TimeSpan Delay { get; init; }
        public string? Fail { get; init; }
        public int TransientChecksRemaining { get; set; }
        public int MaximumActive { get; private set; }
        public ConcurrentQueue<string> Executed { get; } = new();

        public Task CheckConnectionAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public async Task MaterializeAsync(CompiledModel model, CancellationToken cancellationToken)
        {
            Executed.Enqueue(model.Model.Name);
            var active = Interlocked.Increment(ref _active);
            MaximumActive = Math.Max(MaximumActive, active);
            try
            {
                if (Delay > TimeSpan.Zero)
                    await Task.Delay(Delay, cancellationToken);
                if (model.Model.Name == Fail)
                    throw new BuildException("planned failure");
            }
            finally
            {
                Interlocked.Decrement(ref _active);
            }
        }

        public Task<long> CountFailuresAsync(Model model, DataTest test, CancellationToken cancellationToken)
        {
            if (TransientChecksRemaining > 0)
            {
                TransientChecksRemaining--;
                throw new TransientException();
            }
            return Task.FromResult(0L);
        }

        public bool IsTransient(Exception exception) => exception is TransientException;
    }

    private sealed class TransientException : Exception;
}
