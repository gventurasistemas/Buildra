using System.Collections.Immutable;
using DataBuildra.Core;
using DataBuildra.Graph;
using DataBuildra.Planner;
using Xunit;

namespace DataBuildra.Tests;

public sealed class PlannerTests
{
    [Fact]
    public async Task SelectsByNameFqnPathTagTypePackageAndIntersection()
    {
        var planner = new NativeExecutionPlanner();
        var graph = Graph();

        Assert.Equal(["analytics.model.customers", "analytics.model.orders", "analytics.model.revenue", "analytics.test.revenue_check"], Ids(await Plan(planner, graph, "tag:finance")));
        Assert.Equal(["analytics.model.orders"], Ids(await Plan(planner, graph, "path:models/staging/orders.sql")));
        Assert.Equal(["analytics.model.customers", "analytics.model.orders", "analytics.model.revenue", "analytics.test.revenue_check"], Ids(await Plan(planner, graph, "fqn:analytics.model.revenue")));
        Assert.Equal(["analytics.model.customers", "analytics.model.orders", "analytics.model.revenue", "analytics.test.revenue_check"], Ids(await Plan(planner, graph, "type:model")));
        Assert.Equal(["analytics.model.customers", "analytics.model.orders", "analytics.model.revenue", "analytics.test.revenue_check"], Ids(await Plan(planner, graph, "tag:finance,package:analytics")));
    }

    [Fact]
    public async Task ExpandsUpstreamDownstreamAndIncludesIndirectTests()
    {
        var planner = new NativeExecutionPlanner();
        var graph = Graph();

        var upstream = await Plan(planner, graph, "+revenue");
        var downstream = await Plan(planner, graph, "orders+");

        Assert.Equal(["analytics.model.customers", "analytics.model.orders", "analytics.model.revenue", "analytics.test.revenue_check"], Ids(upstream));
        Assert.Equal(["analytics.model.customers", "analytics.model.orders", "analytics.model.revenue", "analytics.test.revenue_check"], Ids(downstream));
        Assert.Equal(["analytics.model.customers", "analytics.model.orders"], upstream.Parents[Id("revenue")].Select(static id => id.Value));
    }

    [Fact]
    public async Task ProducesReproducibleImmutablePlanWithSlicedIndexes()
    {
        var planner = new NativeExecutionPlanner();
        var graph = Graph();
        var request = new SelectionRequest(["revenue"], [], DependencySelectionPolicy.IncludeTransitive);

        var first = await planner.PlanAsync(graph, request, AdapterCapabilities.None, default);
        var second = await planner.PlanAsync(graph, request, AdapterCapabilities.None, default);

        Assert.Equal(Ids(first), Ids(second));
        Assert.Equal(Indexes(first.Parents), Indexes(second.Parents));
        Assert.Equal(["analytics.model.customers", "analytics.model.orders"], first.Parents[Id("revenue")].Select(static id => id.Value));
        Assert.Equal(["select:revenue", "dependencies:IncludeTransitive"], first.AppliedSelectors.ToArray());
        Assert.IsType<ImmutableDictionary<NodeId, ImmutableArray<NodeId>>>(first.Parents);
    }

    [Fact]
    public async Task RejectsExcludedOrUnselectedRequiredDependencies()
    {
        var planner = new NativeExecutionPlanner();
        var graph = Graph();

        var excluded = new SelectionRequest(["revenue"], ["orders"]);
        var explicitOnly = new SelectionRequest(["revenue"], [], DependencySelectionPolicy.RequireExplicit);

        var excludedError = await Assert.ThrowsAsync<BuildException>(() => planner.PlanAsync(graph, excluded, AdapterCapabilities.None, default).AsTask());
        var explicitError = await Assert.ThrowsAsync<BuildException>(() => planner.PlanAsync(graph, explicitOnly, AdapterCapabilities.None, default).AsTask());
        Assert.Contains("requires excluded dependency", excludedError.Message, StringComparison.Ordinal);
        Assert.Contains("requires unselected dependency", explicitError.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RejectsUnavailableCapabilityWithoutAdapterCall()
    {
        var seed = Node("seed_orders", NodeKind.Seed, required: RequiredAdapterCapabilities.Seed);
        var graph = new TypedDependencyGraph().Build([seed]);
        var planner = new NativeExecutionPlanner();

        var error = await Assert.ThrowsAsync<BuildException>(() => planner.PlanAsync(graph, new SelectionRequest([], []), AdapterCapabilities.None, default).AsTask());

        Assert.Equal("Node analytics.seed.seed_orders requires unavailable adapter capability: Seed", error.Message);
        Assert.DoesNotContain(typeof(NativeExecutionPlanner).Assembly.GetReferencedAssemblies(), assembly => assembly.Name!.StartsWith("DataBuildra.Adapters", StringComparison.Ordinal));
    }

    [Fact]
    public async Task HonorsCancellationBeforePlanning()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new NativeExecutionPlanner().PlanAsync(Graph(), new SelectionRequest([], []), AdapterCapabilities.None, cancellation.Token).AsTask());
    }

    private static async Task<ExecutionPlan> Plan(NativeExecutionPlanner planner, GraphDefinition graph, string selector) =>
        await planner.PlanAsync(graph, new SelectionRequest([selector], []), AdapterCapabilities.None, default);

    private static GraphDefinition Graph()
    {
        var orders = Node("orders", NodeKind.Model, path: "models/staging/orders.sql", tags: ["staging"]);
        var customers = Node("customers", NodeKind.Model, path: "models/staging/customers.sql", tags: ["staging"]);
        var revenue = Node("revenue", NodeKind.Model, orders.Id, customers.Id, path: "models/marts/revenue.sql", tags: ["finance"]);
        var check = Node("revenue_check", NodeKind.Test, revenue.Id, path: "tests/revenue_check.yml", tags: ["finance"]);
        return new TypedDependencyGraph().Build([check, revenue, customers, orders]);
    }

    private static CompiledNode Node(
        string name,
        NodeKind kind,
        NodeId? firstDependency = null,
        NodeId? secondDependency = null,
        string? path = null,
        ImmutableHashSet<string>? tags = null,
        RequiredAdapterCapabilities required = RequiredAdapterCapabilities.None) =>
        new(Id(name, kind), "SELECT 1", new NodeId?[] { firstDependency, secondDependency }.Where(static id => id is not null).Cast<NodeId>().ToImmutableArray(), path, tags, required);

    private static NodeId Id(string name, NodeKind kind = NodeKind.Model) => new("analytics", kind, name);

    private static string[] Ids(ExecutionPlan plan) => plan.Nodes.Select(static node => node.Id.Value).ToArray();

    private static string[] Indexes(ImmutableDictionary<NodeId, ImmutableArray<NodeId>> indexes) => indexes
        .OrderBy(static pair => pair.Key.Value, StringComparer.Ordinal)
        .Select(pair => $"{pair.Key.Value}:{string.Join(',', pair.Value.Select(static id => id.Value))}")
        .ToArray();
}
