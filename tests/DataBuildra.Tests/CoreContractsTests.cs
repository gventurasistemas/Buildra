using System.Collections.Immutable;
using System.Reflection;
using DataBuildra.Core;
using DataBuildra.Sdk;
using Xunit;

namespace DataBuildra.Tests;

public sealed class CoreContractsTests
{
    [Fact]
    public void NodeIdIsStableAndRejectsInvalidSegments()
    {
        var id = new NodeId("sales", NodeKind.Model, "revenue", "2");

        Assert.Equal("sales.model.revenue.v2", id.Value);
        Assert.Throws<BuildException>(() => new NodeId("sales", NodeKind.Model, "bad-name"));
    }

    [Fact]
    public void DiagnosticRetainsSafeLocationAndRejectsEmptyMessage()
    {
        var location = new SourceLocation("models/revenue.sql", 3, 12);
        var diagnostic = new Diagnostic("DBR1001", DiagnosticSeverity.Error, "Unknown reference.", location);

        Assert.Equal("models/revenue.sql", diagnostic.Location!.Path);
        Assert.Throws<ArgumentException>(() => new Diagnostic("DBR1001", DiagnosticSeverity.Error, " "));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SourceLocation("/absolute.sql", 1, 1));
    }

    [Fact]
    public void RunContextRequiresUtcAndPositiveParallelism()
    {
        var context = new RunContext(Guid.NewGuid(), "dev", DateTimeOffset.UtcNow, 2, TimeProvider.System);

        Assert.Equal(TimeSpan.Zero, context.StartedAtUtc.Offset);
        Assert.Throws<ArgumentOutOfRangeException>(() => new RunContext(Guid.NewGuid(), "dev", DateTimeOffset.UtcNow, 0, TimeProvider.System));
        Assert.Throws<ArgumentException>(() => new RunContext(Guid.NewGuid(), "dev", DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(1)), 1, TimeProvider.System));
    }

    [Fact]
    public void SdkAsyncBoundariesAcceptCancellationTokens()
    {
        var contracts = new[]
        {
            typeof(IProjectLoader), typeof(IModelCompiler), typeof(IExecutionPlanner), typeof(IEngine),
            typeof(IArtifactStore), typeof(IStateStore), typeof(IAdapterFactory)
        };

        foreach (var contract in contracts)
            Assert.All(contract.GetMethods(), method => Assert.Contains(method.GetParameters(), parameter => parameter.ParameterType == typeof(CancellationToken)));
    }

    [Fact]
    public void ContractCollectionsAreImmutableArrays()
    {
        var node = new CompiledNode(new NodeId("sales", NodeKind.Model, "revenue"), "SELECT 1", ImmutableArray<NodeId>.Empty);
        var plan = new ExecutionPlan([node], AdapterCapabilities.None);

        Assert.IsType<ImmutableArray<CompiledNode>>(plan.Nodes);
        Assert.True(plan.Nodes.IsDefaultOrEmpty is false);
    }
}
