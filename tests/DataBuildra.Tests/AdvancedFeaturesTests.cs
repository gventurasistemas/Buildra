using System.Collections.Immutable;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using DataBuildra.Adapters.Abstractions;
using DataBuildra.Adapters.SqlServer;
using DataBuildra.Advanced;
using DataBuildra.Core;
using DataBuildra.ExtensionHost.Fixture;
using DataBuildra.Engine;
using Xunit;

namespace DataBuildra.Tests;

public sealed class AdvancedFeaturesTests
{
    [Fact]
    public void EnforcedContractReportsMissingExtraTypeAndNullabilityViolations()
    {
        var contract = new ModelContract(true,
        [
            new ContractColumn("id", "bigint", false),
            new ContractColumn("amount", "decimal(18,2)", false)
        ]);
        var actual = ImmutableArray.Create(
            new ContractColumn("id", "nvarchar(20)", false),
            new ContractColumn("unexpected", "int", true));

        var violations = ModelContractValidator.Validate(contract, actual);

        Assert.Equal(["extra_column", "missing_column", "type_mismatch"], violations.Select(x => x.Code).Order());
        Assert.Empty(ModelContractValidator.Validate(new ModelContract(false, contract.Columns), actual));
    }

    [Fact]
    public void ContractEvolutionDetectsBreakingChanges()
    {
        var previous = new ModelContract(true,
        [
            new ContractColumn("id", "bigint", false),
            new ContractColumn("status", "varchar(20)", false)
        ]);
        var current = new ModelContract(true, [new ContractColumn("id", "int", true)]);

        var changes = ModelContractValidator.BreakingChanges(previous, current);

        Assert.Equal(["column_removed", "nullability_weakened", "type_changed"], changes.Select(x => x.Code).Order());
    }

    [Fact]
    public void VersionResolverUsesDeclaredLatestAndRejectsUnknownVersion()
    {
        var definition = new VersionedModelDefinition("sales", "orders", "2",
        [
            new ModelVersionDefinition("1", ModelContract.NotEnforced, new DateOnly(2026, 1, 1)),
            new ModelVersionDefinition("2", ModelContract.NotEnforced)
        ]);

        var resolved = ModelVersionResolver.Resolve(definition, null, new DateOnly(2026, 12, 11));

        Assert.Equal("2", resolved.Version);
        Assert.False(resolved.IsDeprecated);
        Assert.Throws<BuildException>(() => ModelVersionResolver.Resolve(definition, "3", new DateOnly(2026, 12, 11)));
    }

    [Theory]
    [InlineData(ResourceAccess.Private, "sales", "finance", true)]
    [InlineData(ResourceAccess.Private, "sales", "marketing", false)]
    [InlineData(ResourceAccess.Protected, "sales", "marketing", true)]
    [InlineData(ResourceAccess.Protected, "other", "finance", false)]
    [InlineData(ResourceAccess.Public, "other", "marketing", true)]
    public void AccessPolicyEnforcesGroupAndPackageBoundaries(ResourceAccess access, string callerPackage, string callerGroup, bool allowed)
    {
        var model = new GovernedModel(new NodeId("sales", NodeKind.Model, "revenue"), "finance", access);
        var decision = AccessPolicy.Evaluate(new ReferenceContext(callerPackage, callerGroup), model);
        Assert.Equal(allowed, decision.Allowed);
    }

    [Fact]
    public void ExposureRequiresKnownDependenciesAndOwner()
    {
        var model = new NodeId("sales", NodeKind.Model, "revenue");
        var missing = new NodeId("sales", NodeKind.Model, "missing");
        var exposure = new ExposureDefinition(
            "executive_dashboard",
            ExposureKind.Dashboard,
            new ResourceOwner("Analytics", "analytics@example.test"),
            new Uri("https://example.test/dashboard"),
            [model, missing]);

        var violations = ExposureValidator.Validate(exposure, [model]);

        Assert.Single(violations);
        Assert.Equal("missing_dependency", violations[0].Code);
    }

    [Fact]
    public void MetricCompilerGeneratesParameterizedJoinGroupAndFilterSql()
    {
        var semanticModel = SalesSemanticModel(JoinCardinality.ManyToOne);
        var metric = new MetricDefinition("revenue", "orders", "amount");
        var query = new MetricQuery("revenue", ["region"],
        [
            new MetricFilter("status", MetricFilterOperator.Equal, TypedValue.String("paid"))
        ]);

        var command = MetricSqlCompiler.Compile(semanticModel, metric, query, new SqlServerDialect());

        Assert.Contains("SUM(t0.[amount]) AS [revenue]", command.Sql, StringComparison.Ordinal);
        Assert.Contains("INNER JOIN [analytics].[customers] AS j0", command.Sql, StringComparison.Ordinal);
        Assert.Contains("WHERE t0.[status] = @p0", command.Sql, StringComparison.Ordinal);
        Assert.Contains("GROUP BY j0.[region]", command.Sql, StringComparison.Ordinal);
        Assert.Equal("paid", Assert.Single(command.Parameters).Value);
    }

    [Theory]
    [InlineData(JoinCardinality.OneToMany)]
    [InlineData(JoinCardinality.ManyToMany)]
    public void MetricCompilerRejectsFanOut(JoinCardinality cardinality)
    {
        var model = SalesSemanticModel(cardinality);
        var metric = new MetricDefinition("revenue", "orders", "amount");
        var query = new MetricQuery("revenue", ["region"], []);

        var error = Assert.Throws<BuildException>(() => MetricSqlCompiler.Compile(model, metric, query, new SqlServerDialect()));
        Assert.Contains("fan-out", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ProcedurePlannerRequiresOptInTypedParametersAndExplicitDependencies()
    {
        var dependency = new NodeId("sales", NodeKind.Model, "revenue");
        var definition = new ProcedureDefinition(
            new AdapterRelation("ops", "refresh_cube"),
            [dependency],
            [
                new ProcedureParameterDefinition("as_of", TypedValueKind.Date, true),
                new ProcedureParameterDefinition("force", TypedValueKind.Boolean, false)
            ]);
        var arguments = ImmutableDictionary<string, TypedValue>.Empty
            .Add("as_of", TypedValue.Date(new DateOnly(2026, 12, 11)));

        Assert.Throws<BuildException>(() => ProcedurePlanner.Plan(definition, arguments, AdvancedExecutionPolicy.DenyAll));
        var command = ProcedurePlanner.Plan(definition, arguments, new AdvancedExecutionPolicy(true, false));

        Assert.Equal(dependency, Assert.Single(command.Dependencies));
        Assert.Equal(new DateOnly(2026, 12, 11), Assert.Single(command.Parameters).Value);
        Assert.Throws<BuildException>(() => ProcedurePlanner.Plan(
            definition,
            arguments.SetItem("force", TypedValue.String("yes")),
            new AdvancedExecutionPolicy(true, false)));
    }

    [Fact]
    public void ProcedurePlannerRejectsForgedTypedValues()
    {
        var definition = new ProcedureDefinition(new AdapterRelation("ops", "refresh_cube"), [],
            [new ProcedureParameterDefinition("force", TypedValueKind.Boolean, true)]);
        var arguments = ImmutableDictionary<string, TypedValue>.Empty.Add("force", new TypedValue(TypedValueKind.Boolean, "not a boolean"));
        Assert.Throws<BuildException>(() => ProcedurePlanner.Plan(definition, arguments, new AdvancedExecutionPolicy(true, false)));
    }

    [Fact]
    public async Task ProcedureExecutorRequiresPolicyDependenciesAndSqlServerBeforeOpeningSession()
    {
        var dependency = new NodeId("sales", NodeKind.Model, "orders");
        var definition = new ProcedureDefinition(new AdapterRelation("ops", "refresh_cube"), [dependency],
            [new ProcedureParameterDefinition("force", TypedValueKind.Boolean, true)]);
        var arguments = ImmutableDictionary<string, TypedValue>.Empty.Add("force", TypedValue.Boolean(true));
        var adapter = new ProcedureTestAdapter("sqlserver");
        await Assert.ThrowsAsync<BuildException>(() => ProcedureExecutor.ExecuteAsync(adapter, definition, arguments, AdvancedExecutionPolicy.DenyAll, [dependency], CancellationToken.None));
        await Assert.ThrowsAsync<BuildException>(() => ProcedureExecutor.ExecuteAsync(adapter, definition, arguments, new AdvancedExecutionPolicy(true, false), [], CancellationToken.None));
        var other = new ProcedureTestAdapter("postgres");
        await Assert.ThrowsAsync<BuildException>(() => ProcedureExecutor.ExecuteAsync(other, definition, arguments, new AdvancedExecutionPolicy(true, false), [dependency], CancellationToken.None));
        Assert.Equal(0, adapter.OpenCount);
        Assert.Equal(0, other.OpenCount);
        var result = await ProcedureExecutor.ExecuteAsync(adapter, definition, arguments, new AdvancedExecutionPolicy(true, false), [dependency], CancellationToken.None);
        Assert.Equal(1, result.AffectedRows);
        Assert.Equal("EXEC [ops].[refresh_cube] @force = @p0", adapter.Command!.Sql);
        Assert.Equal(true, Assert.Single(adapter.Command.Parameters).Value);
        Assert.True(adapter.Disposed);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProcedureBuildActionFollowsDependencyOutcome(bool failParent)
    {
        var parent = new NodeId("sales", NodeKind.Model, "orders");
        var adapter = new ProcedureTestAdapter("sqlserver");
        var definition = new ProcedureDefinition(new AdapterRelation("ops", "refresh_cube"), [parent], []);
        var procedure = ProcedureBuildAction.Create("procedure:refresh", adapter, definition,
            ImmutableDictionary<string, TypedValue>.Empty, new AdvancedExecutionPolicy(true, false));
        var actions = new[]
        {
            new BuildActionNode(parent.Value, [], _ => failParent ? Task.FromException(new BuildException("failed")) : Task.CompletedTask),
            procedure
        };
        var results = await BuildActionEngine.RunAsync(actions, 2, false, CancellationToken.None);
        Assert.Equal(failParent ? NodeStatus.Skipped : NodeStatus.Success, results.Single(x => x.Name == procedure.Name).Status);
        Assert.Equal(failParent ? 0 : 1, adapter.OpenCount);
        await Assert.ThrowsAsync<BuildException>(() => BuildActionEngine.RunAsync([procedure], 1, false, CancellationToken.None));
    }

    private sealed class ProcedureTestAdapter(string name) : IDataBuildraAdapter, IAdapterSession
    {
        public string Name => name;
        public Version ContractVersion => AdapterContract.Version;
        public AdapterCapabilities Capabilities => AdapterCapabilities.None;
        public IAdapterDialect Dialect => new SqlServerDialect();
        public int OpenCount { get; private set; }
        public bool Disposed { get; private set; }
        public AdapterCommand? Command { get; private set; }
        public ValueTask<IAdapterSession> OpenSessionAsync(CancellationToken cancellationToken) { cancellationToken.ThrowIfCancellationRequested(); OpenCount++; return ValueTask.FromResult<IAdapterSession>(this); }
        public ValueTask<AdapterCommandResult> ExecuteAsync(AdapterCommand command, CancellationToken cancellationToken) { cancellationToken.ThrowIfCancellationRequested(); Command = command; return ValueTask.FromResult(new AdapterCommandResult(1)); }
        public ValueTask<ImmutableArray<AdapterRow>> QueryAsync(AdapterCommand command, CancellationToken cancellationToken) => throw new NotSupportedException();
        public ValueTask<CatalogRelation?> GetRelationAsync(AdapterRelation relation, CancellationToken cancellationToken) => throw new NotSupportedException();
        public ValueTask<IAdapterTransaction> BeginTransactionAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public ValueTask DisposeAsync() { Disposed = true; return ValueTask.CompletedTask; }
    }

    [Fact]
    public void MetricCompilerRejectsForgedTypedValues()
    {
        var query = new MetricQuery("revenue", [],
            [new MetricFilter("status", MetricFilterOperator.Equal, new TypedValue(TypedValueKind.Boolean, "not a boolean"))]);
        Assert.Throws<BuildException>(() => MetricSqlCompiler.Compile(
            SalesSemanticModel(JoinCardinality.ManyToOne), new MetricDefinition("revenue", "orders", "amount"), query, new SqlServerDialect()));
    }

    [Fact]
    public async Task ExtensionRunsOutOfProcessWithHashAndEnvironmentAllowlist()
    {
        var fixture = typeof(ExtensionHostMarker).Assembly.Location;
        var dotnet = DotNetHostPath();
        var definition = new ExtensionDefinition(
            "echo",
            AdvancedContract.Version,
            dotnet,
            [fixture],
            Path.GetDirectoryName(fixture)!,
            TimeSpan.FromSeconds(10),
            16 * 1024,
            ["DATABUILDRA_ALLOWED"]);
        var policy = ExtensionExecutionPolicy.Create(
            true,
            [(dotnet, Sha256(dotnet))],
            Path.GetDirectoryName(fixture)!,
            new Dictionary<string, string>
            {
                ["DATABUILDRA_ALLOWED"] = "visible",
                ["DATABUILDRA_SECRET"] = "must-not-leak"
            });
        var request = new ExtensionRequest(
            "echo",
            ImmutableDictionary<string, TypedValue>.Empty.Add("message", TypedValue.String("hello")),
            []);

        var response = await ExtensionProcessRunner.RunAsync(definition, request, policy, CancellationToken.None);

        Assert.True(response.Success);
        Assert.NotEqual(Environment.ProcessId, response.ProcessId);
        Assert.Equal("hello", response.Outputs["echo"].GetString());
        Assert.Equal("visible", response.Outputs["allowed"].GetString());
        Assert.Equal(JsonValueKind.Null, response.Outputs["secret"].ValueKind);
    }

    [Fact]
    public async Task ExtensionTimeoutTerminatesChildAndMajorVersionMismatchIsRejected()
    {
        var fixture = typeof(ExtensionHostMarker).Assembly.Location;
        var dotnet = DotNetHostPath();
        var policy = ExtensionExecutionPolicy.Create(
            true,
            [(dotnet, Sha256(dotnet))],
            Path.GetDirectoryName(fixture)!,
            new Dictionary<string, string>());
        var parameters = ImmutableDictionary<string, TypedValue>.Empty.Add("message", TypedValue.String("wait"));
        var incompatible = new ExtensionDefinition("bad", new Version(2, 0), dotnet, [fixture], Path.GetDirectoryName(fixture)!, TimeSpan.FromSeconds(1), 4096, []);
        await Assert.ThrowsAsync<BuildException>(() => ExtensionProcessRunner.RunAsync(incompatible, new ExtensionRequest("echo", parameters, []), policy, CancellationToken.None));

        var slow = new ExtensionDefinition("slow", AdvancedContract.Version, dotnet, [fixture], Path.GetDirectoryName(fixture)!, TimeSpan.FromMilliseconds(200), 4096, []);
        var error = await Assert.ThrowsAsync<TimeoutException>(() => ExtensionProcessRunner.RunAsync(slow, new ExtensionRequest("sleep", parameters, []), policy, CancellationToken.None));
        Assert.Contains("timed out", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("flood_stdout")]
    [InlineData("flood_stderr")]
    public async Task ExtensionOutputLimitStopsFloodWithoutWaitingForTimeout(string operation)
    {
        var fixture = typeof(ExtensionHostMarker).Assembly.Location;
        var dotnet = DotNetHostPath();
        var root = Path.GetDirectoryName(fixture)!;
        var definition = new ExtensionDefinition("flood", AdvancedContract.Version, dotnet, [fixture], root, TimeSpan.FromSeconds(6), 4096, []);
        var policy = ExtensionExecutionPolicy.Create(true, [(dotnet, Sha256(dotnet))], root, new Dictionary<string, string>());
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var error = await Assert.ThrowsAsync<BuildException>(() => ExtensionProcessRunner.RunAsync(
            definition, new ExtensionRequest(operation, ImmutableDictionary<string, TypedValue>.Empty, []), policy, CancellationToken.None));
        Assert.Contains("output exceeds", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(5), "Output limit must terminate the process before its timeout.");
    }

    private static SemanticModelDefinition SalesSemanticModel(JoinCardinality cardinality) => new(
        "orders",
        new AdapterRelation("analytics", "orders"),
        ["order_id"],
        [
            new SemanticDimension("status", "status"),
            new SemanticDimension("region", "region", "customer")
        ],
        [new SemanticMeasure("amount", "amount", MetricAggregation.Sum)],
        [new SemanticJoin("customer", new AdapterRelation("analytics", "customers"), "customer_id", "id", cardinality)]);

    private static string DotNetHostPath()
    {
        var runtime = new DirectoryInfo(RuntimeEnvironment.GetRuntimeDirectory());
        var root = runtime.Parent?.Parent?.Parent ?? throw new InvalidOperationException("Cannot locate the dotnet host.");
        return Path.Combine(root.FullName, OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet");
    }

    private static string Sha256(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
}
