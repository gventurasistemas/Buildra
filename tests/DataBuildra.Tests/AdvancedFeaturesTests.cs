using System.Collections.Immutable;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using DataBuildra.Adapters.Abstractions;
using DataBuildra.Adapters.SqlServer;
using DataBuildra.Advanced;
using DataBuildra.Core;
using DataBuildra.ExtensionHost.Fixture;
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
