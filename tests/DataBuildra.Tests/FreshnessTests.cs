using DataBuildra.Adapters.SqlServer;
using DataBuildra.Core;
using DataBuildra.Loader;
using Xunit;

namespace DataBuildra.Tests;

public sealed class FreshnessTests
{
    private static readonly FreshnessPolicy Policy = new("loaded_at", TimeSpan.FromHours(1), TimeSpan.FromHours(2));
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(-30, FreshnessStatus.Error)]
    [InlineData(30, FreshnessStatus.Fresh)]
    [InlineData(90, FreshnessStatus.Warn)]
    [InlineData(120, FreshnessStatus.Error)]
    public void EvaluatesSlaAndFutureTimestamps(int ageMinutes, FreshnessStatus expected)
    {
        var result = FreshnessEvaluator.Evaluate(Now.AddMinutes(-ageMinutes), Policy, Now);
        Assert.Equal(expected, result.Status);
    }

    [Fact]
    public void NullAndUnavailableSourcesProduceExplicitDiagnostics()
    {
        Assert.Equal(FreshnessStatus.Error, FreshnessEvaluator.Evaluate(null, Policy, Now).Status);
        Assert.Equal(FreshnessStatus.Unavailable, FreshnessResult.Unavailable(Now, "Connection failed.").Status);
    }

    [Fact]
    public void RejectsNonUtcPolicyAndTimestamp()
    {
        Assert.Throws<BuildException>(() => new FreshnessPolicy("loaded_at", TimeSpan.Zero, TimeSpan.FromMinutes(1), "America/Sao_Paulo"));
        Assert.Throws<BuildException>(() => FreshnessEvaluator.Evaluate(Now.ToOffset(TimeSpan.FromHours(-3)), Policy, Now));
    }

    [Fact]
    public void LoaderRetainsSourceMetadataAndSqlUsesQuotedIdentifier()
    {
        var root = Directory.CreateTempSubdirectory("databuildra-freshness-");
        try
        {
            File.WriteAllText(Path.Combine(root.FullName, "databuildra.yml"), """
                name: demo
                config_version: 1
                profile: warehouse
                sources:
                  raw:
                    schema: landing
                    tables: {orders: orders}
                    columns: {orders: [id, loaded_at]}
                    owners: {orders: analytics}
                    freshness:
                      orders: {loaded_at: loaded_at, warn_after_minutes: 60, error_after_minutes: 120, timezone: UTC}
                """);
            var models = Directory.CreateDirectory(Path.Combine(root.FullName, "models", "staging"));
            File.WriteAllText(Path.Combine(models.FullName, "orders.sql"), "SELECT 1 AS id");

            var source = ProjectLoader.Load(root.FullName).SourceDefinitions!["raw.orders"];
            Assert.Equal("analytics", source.Owner);
            Assert.Equal(["id", "loaded_at"], source.Columns);
            Assert.Equal("SELECT MAX([loaded_at]) FROM [landing].[orders];", SqlServerAdapter.RenderFreshnessSql(source.Relation, source.Freshness!));
        }
        finally { root.Delete(true); }
    }

    [Fact]
    public void LoaderRejectsExecutableSourceHooks()
    {
        var root = Directory.CreateTempSubdirectory("databuildra-source-hook-");
        try
        {
            File.WriteAllText(Path.Combine(root.FullName, "databuildra.yml"), """
                name: demo
                config_version: 1
                profile: warehouse
                sources:
                  raw:
                    tables: {orders: orders}
                    hooks: ["DELETE FROM raw.orders"]
                """);
            var models = Directory.CreateDirectory(Path.Combine(root.FullName, "models", "staging"));
            File.WriteAllText(Path.Combine(models.FullName, "orders.sql"), "SELECT 1 AS id");

            Assert.Throws<BuildException>(() => ProjectLoader.Load(root.FullName));
        }
        finally { root.Delete(true); }
    }
}
