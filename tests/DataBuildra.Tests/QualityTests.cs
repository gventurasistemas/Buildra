using DataBuildra.Adapters.Abstractions;
using DataBuildra.Adapters.SqlServer;
using DataBuildra.Compiler;
using DataBuildra.Core;
using DataBuildra.Engine;
using DataBuildra.Loader;
using Xunit;

namespace DataBuildra.Tests;

public sealed class QualityTests
{
    [Fact]
    public async Task ErrorViolationAndQueryFailureHaveDistinctOutcomes()
    {
        var violation = await RunAsync(new DataTest("id", "accepted_values", AcceptedValues: ["A", "B"]), failures: 2);
        var executionError = await RunAsync(new DataTest(null, "singular", Sql: "select invalid"), throws: true);

        Assert.Equal((NodeStatus.Failed, QualityOutcome.Violation), (violation.Status, violation.Quality));
        Assert.Equal((NodeStatus.Failed, QualityOutcome.ExecutionError), (executionError.Status, executionError.Quality));
        Assert.DoesNotContain("select invalid", executionError.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task WarningDoesNotFailBuildAndAllGenericKindsAreDispatched()
    {
        var adapter = new QualityAdapter { Failures = 1 };
        var tests = new[]
        {
            new DataTest("id", "not_null", TestSeverity.Warn),
            new DataTest("id", "unique", TestSeverity.Warn),
            new DataTest("status", "accepted_values", TestSeverity.Warn, ["open", "closed"]),
            new DataTest("customer_id", "relationships", TestSeverity.Warn, RelatedModel: "customers", RelatedColumn: "id")
        };
        var results = await new ExecutionEngine(adapter).RunAsync(Compile(tests), new ExecutionOptions(false, true), default);

        var result = Assert.Single(results);
        Assert.Equal(NodeStatus.Success, result.Status);
        Assert.Equal(QualityOutcome.Warning, result.Quality);
        Assert.Equal(["not_null", "unique", "accepted_values", "relationships"], adapter.Kinds);
    }

    [Fact]
    public async Task StoreFailuresRequiresOptInAndPersistsOnlyCount()
    {
        var test = new DataTest("id", "not_null", StoreFailures: true);
        var denied = await RunAsync(test, failures: 3, allowStoreFailures: false);
        Assert.Equal(QualityOutcome.ExecutionError, denied.Quality);

        var adapter = new QualityAdapter { Failures = 3 };
        var result = Assert.Single(await new ExecutionEngine(adapter).RunAsync(Compile([test]), new ExecutionOptions(false, true, allowStoreFailures: true), default));
        Assert.Equal(QualityOutcome.Violation, result.Quality);
        Assert.Equal(3, adapter.StoredCount);
        Assert.Null(adapter.StoredSql);
    }

    [Fact]
    public void SqlServerGenericTestsUseQuotingAndValueParameters()
    {
        var model = new Model("orders", "models/orders.sql", new Relation("sales", "orders"), Materialization.View, "SELECT 1", []);
        var accepted = SqlServerAdapter.RenderQualitySql(model, new DataTest("state", "accepted_values", AcceptedValues: ["open", "closed"]));
        var relationships = SqlServerAdapter.RenderQualitySql(model, new DataTest("customer_id", "relationships", RelatedModel: "customers", RelatedColumn: "id"));

        Assert.Contains("@value0, @value1", accepted, StringComparison.Ordinal);
        Assert.DoesNotContain("open", accepted, StringComparison.Ordinal);
        Assert.Contains("[customers]", relationships, StringComparison.Ordinal);
    }

    [Fact]
    public void LoaderReadsSeveritySingularAndStoreFailuresFixture()
    {
        var root = Directory.CreateTempSubdirectory("databuildra-quality-");
        try
        {
            File.WriteAllText(Path.Combine(root.FullName, "databuildra.yml"), """
                name: demo
                config_version: 1
                profile: warehouse
                model_tests:
                  orders:
                    - {column: state, kind: accepted_values, accepted_values: [open, closed], severity: warn}
                    - {kind: singular, sql: "SELECT 1 WHERE 1 = 0", store_failures: true}
                """);
            var folder = Directory.CreateDirectory(Path.Combine(root.FullName, "models", "staging"));
            File.WriteAllText(Path.Combine(folder.FullName, "orders.sql"), "SELECT 1 AS state");

            var tests = Assert.Single(ProjectLoader.Load(root.FullName).Models).Tests;
            Assert.Equal(TestSeverity.Warn, tests[0].Severity);
            Assert.Equal(["open", "closed"], tests[0].AcceptedValues);
            Assert.Equal("singular", tests[1].Kind);
            Assert.True(tests[1].StoreFailures);
        }
        finally { root.Delete(true); }
    }

    private static async Task<NodeResult> RunAsync(DataTest test, long failures = 0, bool throws = false, bool allowStoreFailures = false)
    {
        var adapter = new QualityAdapter { Failures = failures, ThrowOnCount = throws };
        return Assert.Single(await new ExecutionEngine(adapter).RunAsync(Compile([test]), new ExecutionOptions(false, true, allowStoreFailures: allowStoreFailures), default));
    }

    private static IReadOnlyList<CompiledModel> Compile(IReadOnlyList<DataTest> tests)
    {
        var model = new Model("orders", "models/orders.sql", new Relation("analytics", "orders"), Materialization.View, "SELECT 1 AS id", tests);
        var project = new Project("demo", ".", "demo", [model], new Dictionary<string, Relation>());
        return ModelCompiler.Compile(project);
    }

    private sealed class QualityAdapter : IDatabaseAdapter, IQualityFailureStore
    {
        public long Failures { get; init; }
        public bool ThrowOnCount { get; init; }
        public List<string> Kinds { get; } = [];
        public long StoredCount { get; private set; }
        public string? StoredSql { get; private set; }
        public Task CheckConnectionAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public Task MaterializeAsync(CompiledModel model, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<long> CountFailuresAsync(Model model, DataTest test, CancellationToken cancellationToken)
        {
            Kinds.Add(test.Kind);
            if (ThrowOnCount) throw new InvalidOperationException("database query failure");
            return Task.FromResult(Failures);
        }
        public Task StoreFailureCountAsync(Model model, DataTest test, long failures, CancellationToken cancellationToken)
        {
            StoredCount = failures;
            return Task.CompletedTask;
        }
    }
}
