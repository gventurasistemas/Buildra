using DataBuildra.Adapters.SqlServer;
using DataBuildra.Compiler;
using DataBuildra.Core;
using Xunit;

namespace DataBuildra.Tests;

public sealed class MaterializationTests
{
    [Fact]
    public void CompilesEphemeralDependencyAsCteWithoutPhysicalRelation()
    {
        var ephemeral = Model("base", Materialization.Ephemeral, "SELECT 1 AS id");
        var consumer = Model("consumer", Materialization.View, "SELECT * FROM {{ ref('base') }}");

        var compiled = ModelCompiler.Compile(Project(ephemeral, consumer));
        var output = compiled.Single(node => node.Model.Name == "consumer");

        Assert.Equal(["base"], output.Dependencies);
        Assert.StartsWith("WITH [base] AS", output.Sql, StringComparison.Ordinal);
        Assert.Contains("SELECT 1 AS id", output.Sql, StringComparison.Ordinal);
        Assert.Contains("FROM [base]", output.Sql, StringComparison.Ordinal);
        Assert.DoesNotContain("FROM [analytics].[base]", output.Sql, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("duckdb", "WITH \"base\" AS", "FROM \"base\"")]
    [InlineData("postgres", "WITH \"base\" AS", "FROM \"base\"")]
    [InlineData("sqlserver", "WITH [base] AS", "FROM [base]")]
    public void CompilesEphemeralCtesWithTheSelectedDialect(string adapter, string cte, string reference)
    {
        var ephemeral = Model("base", Materialization.Ephemeral, "WITH source AS (SELECT 'it''s; safe' AS marker) SELECT marker FROM source");
        var consumer = Model("consumer", Materialization.View, "SELECT marker FROM {{ ref('base') }}");

        var output = ModelCompiler.Compile(Project(ephemeral, consumer), adapterName: adapter).Single(node => node.Model.Name == "consumer");

        Assert.StartsWith(cte, output.Sql, StringComparison.Ordinal);
        Assert.Contains(reference, output.Sql, StringComparison.Ordinal);
        Assert.Contains("'it''s; safe'", output.Sql, StringComparison.Ordinal);
    }

    [Fact]
    public void DetectsEphemeralCyclesBeforeRenderingCte()
    {
        var first = Model("first", Materialization.Ephemeral, "SELECT * FROM {{ ref('second') }}");
        var second = Model("second", Materialization.Ephemeral, "SELECT * FROM {{ ref('first') }}");

        var error = Assert.Throws<BuildException>(() => ModelCompiler.Compile(Project(first, second)));

        Assert.Contains("Ephemeral dependency cycle", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CompilesLeadingCommentAndCteAndPermitsSemicolonInsideStringLiteral()
    {
        var model = Model("commented", Materialization.View, "-- generated\nWITH source AS (SELECT ';' AS marker) SELECT marker FROM source;");

        var compiled = Assert.Single(ModelCompiler.Compile(Project(model)));

        Assert.StartsWith("WITH source", compiled.Sql, StringComparison.Ordinal);
        Assert.Contains("';'", compiled.Sql, StringComparison.Ordinal);
        Assert.DoesNotContain(";\n", compiled.Sql, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsMultipleStatementsOutsideStringLiterals()
    {
        var model = Model("invalid", Materialization.View, "SELECT 1; SELECT 2");

        var error = Assert.Throws<BuildException>(() => ModelCompiler.Compile(Project(model)));

        Assert.Contains("Multiple statements", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void PermitsSemicolonsInsideLineAndBlockComments()
    {
        var model = Model("commented", Materialization.View, "SELECT 1 AS id -- ; ignored\n/* ; ignored */");

        var compiled = Assert.Single(ModelCompiler.Compile(Project(model)));

        Assert.Contains("/* ; ignored */", compiled.Sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TableSwapCreatesStagingBeforeRenamingPriorTargetAndRollsBackOnFailure()
    {
        var node = new CompiledModel(Model("orders", Materialization.Table, "SELECT 1 AS id"), "SELECT 1 AS id", []);
        var plan = SqlServerMaterialization.CreateTableSwapPlan(node, Guid.Parse("11111111-1111-1111-1111-111111111111"));

        var stage = plan.Sql.IndexOf("SELECT * INTO", StringComparison.Ordinal);
        var renamePrior = plan.Sql.IndexOf("EXEC sp_rename", stage, StringComparison.Ordinal);
        var renameStaging = plan.Sql.LastIndexOf("EXEC sp_rename", StringComparison.Ordinal);

        Assert.True(stage >= 0 && stage < renamePrior && renamePrior < renameStaging);
        Assert.Contains("sp_getapplock", plan.Sql, StringComparison.Ordinal);
        Assert.Contains("IF XACT_STATE() <> 0 ROLLBACK TRANSACTION", plan.Sql, StringComparison.Ordinal);
        Assert.DoesNotContain("DROP TABLE [analytics].[orders];", plan.Sql, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsEphemeralDirectMaterialization()
    {
        var node = new CompiledModel(Model("base", Materialization.Ephemeral, "SELECT 1 AS id"), "SELECT 1 AS id", []);

        Assert.Equal(string.Empty, SqlServerMaterialization.Render(node, Guid.Empty));
    }

    private static Project Project(params Model[] models) => new("demo", ".", "demo", models, new Dictionary<string, Relation>());

    private static Model Model(string name, Materialization materialization, string sql) =>
        new(name, $"models/{name}.sql", new Relation("analytics", name), materialization, sql, []);
}
