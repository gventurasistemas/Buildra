using DataBuildra.Compiler;
using DataBuildra.Core;
using Xunit;

namespace DataBuildra.Tests;

public sealed class CompilationSessionTests
{
    [Fact]
    public void PlanIsCompiledOnceAndPreservesSqlAndDependencies()
    {
        var upstream = new Model("upstream", "models/upstream.sql", new Relation("analytics", "upstream"), Materialization.View, "SELECT 1 AS id", []);
        var downstream = new Model("downstream", "models/downstream.sql", new Relation("analytics", "downstream"), Materialization.View, "SELECT * FROM {{ ref('upstream') }}", []);
        var project = new Project("session", ".", "dev", [upstream, downstream], new Dictionary<string, Relation>());
        var session = new CompilationSession(project, "sqlserver");

        var first = session.Plan;
        var second = session.Plan;

        Assert.Same(first, second);
        Assert.Equal(1, session.CompileCount);
        var compiled = Assert.Single(first, node => node.Model.Name == "downstream");
        Assert.Equal("upstream", Assert.Single(compiled.Dependencies));
        Assert.Contains("[analytics].[upstream]", compiled.Sql, StringComparison.Ordinal);
    }
}
