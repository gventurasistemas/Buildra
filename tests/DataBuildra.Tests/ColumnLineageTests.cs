using System.Text.Json;
using DataBuildra.Artifacts;
using DataBuildra.Core;
using DataBuildra.Lineage;
using Xunit;

namespace DataBuildra.Tests;

public sealed class ColumnLineageTests
{
    [Fact]
    public void ResolvesAliasesAndDirectCopies()
    {
        var result = Analyze(
            "SELECT o.id AS order_id, o.amount FROM raw.orders AS o",
            SqlDialect.SqlServer,
            new LineageRelationSchema("raw.orders", ["id", "amount"]));

        AssertFinding(result, "order_id", LineageConfidence.Exact, "raw.orders", "id");
        AssertFinding(result, "amount", LineageConfidence.Exact, "raw.orders", "amount");
    }

    [Fact]
    public void PropagatesCteAndMarksExpressionDerived()
    {
        var result = Analyze(
            "WITH base AS (SELECT id, amount FROM raw.orders) SELECT id, amount * 1.2 AS gross FROM base",
            SqlDialect.PostgreSql,
            new LineageRelationSchema("raw.orders", ["id", "amount"]));

        AssertFinding(result, "id", LineageConfidence.Exact, "raw.orders", "id");
        AssertFinding(result, "gross", LineageConfidence.Derived, "raw.orders", "amount");
    }

    [Fact]
    public void ExpandsQualifiedStarFromCatalog()
    {
        var result = Analyze(
            "SELECT o.*, c.name AS customer_name FROM raw.orders o JOIN raw.customers c ON o.customer_id = c.id",
            SqlDialect.DuckDb,
            new LineageRelationSchema("raw.orders", ["id", "customer_id", "amount"]),
            new LineageRelationSchema("raw.customers", ["id", "name"]));

        AssertFinding(result, "id", LineageConfidence.Exact, "raw.orders", "id");
        AssertFinding(result, "customer_id", LineageConfidence.Exact, "raw.orders", "customer_id");
        AssertFinding(result, "amount", LineageConfidence.Exact, "raw.orders", "amount");
        AssertFinding(result, "customer_name", LineageConfidence.Exact, "raw.customers", "name");
    }

    [Fact]
    public void AmbiguousColumnProducesUnknownWithoutInventedSources()
    {
        var result = Analyze(
            "SELECT id FROM raw.orders o JOIN raw.customers c ON o.customer_id = c.id",
            SqlDialect.SqlServer,
            new LineageRelationSchema("raw.orders", ["id", "customer_id"]),
            new LineageRelationSchema("raw.customers", ["id"]));

        var finding = Assert.Single(result.Columns);
        Assert.Equal("id", finding.TargetColumn);
        Assert.Equal(LineageConfidence.Unknown, finding.Confidence);
        Assert.Empty(finding.Sources);
        Assert.Contains("ambiguous", finding.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void StarWithoutCatalogProducesUnknownWithoutInventedSources()
    {
        var result = Analyze("SELECT x.* FROM external.dynamic_source x", SqlDialect.PostgreSql);

        var finding = Assert.Single(result.Columns);
        Assert.Equal("x.*", finding.TargetColumn);
        Assert.Equal(LineageConfidence.Unknown, finding.Confidence);
        Assert.Empty(finding.Sources);
        Assert.Contains("catalog", finding.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(SqlDialect.SqlServer, "SELECT [o].[id] AS [order_id] FROM [raw].[orders] AS [o]")]
    [InlineData(SqlDialect.PostgreSql, "SELECT \"o\".\"id\" AS \"order_id\" FROM \"raw\".\"orders\" AS \"o\"")]
    [InlineData(SqlDialect.DuckDb, "SELECT \"o\".\"id\" AS \"order_id\" FROM \"raw\".\"orders\" AS \"o\"")]
    public void SupportsDialectIdentifierQuoting(SqlDialect dialect, string sql)
    {
        var result = Analyze(sql, dialect, new LineageRelationSchema("raw.orders", ["id"]));
        AssertFinding(result, "order_id", LineageConfidence.Exact, "raw.orders", "id");
    }

    [Fact]
    public void UnsupportedDynamicSqlIsUnknown()
    {
        var result = Analyze("EXEC sp_executesql N'SELECT id FROM raw.orders'", SqlDialect.SqlServer);

        var finding = Assert.Single(result.Columns);
        Assert.Equal(LineageConfidence.Unknown, finding.Confidence);
        Assert.Empty(finding.Sources);
        Assert.NotEmpty(result.Diagnostics);
    }

    [Fact]
    public void AmbiguousGlobalStarDoesNotCreateEdgesForDuplicateColumn()
    {
        var result = Analyze(
            "SELECT * FROM raw.orders o JOIN raw.customers c ON o.customer_id = c.id",
            SqlDialect.SqlServer,
            new LineageRelationSchema("raw.orders", ["id", "customer_id"]),
            new LineageRelationSchema("raw.customers", ["id", "name"]));

        var duplicate = Assert.Single(result.Columns.Where(item => item.TargetColumn == "id"));
        Assert.Equal(LineageConfidence.Unknown, duplicate.Confidence);
        Assert.Empty(duplicate.Sources);
        AssertFinding(result, "customer_id", LineageConfidence.Exact, "raw.orders", "customer_id");
        AssertFinding(result, "name", LineageConfidence.Exact, "raw.customers", "name");
    }

    [Fact]
    public void CteStarPropagatesPhysicalOrigins()
    {
        var result = Analyze(
            "WITH base AS (SELECT o.* FROM raw.orders o) SELECT base.id FROM base",
            SqlDialect.SqlServer,
            new LineageRelationSchema("raw.orders", ["id", "amount"]));

        AssertFinding(result, "id", LineageConfidence.Exact, "raw.orders", "id");
    }

    [Theory]
    [InlineData(SqlDialect.SqlServer, "-- leading comment\nSELECT [o].[id] AS [order_id] /* keep 'quoted' text */ FROM [raw].[orders] AS [o]")]
    [InlineData(SqlDialect.PostgreSql, "/* leading */ SELECT \"o\".\"id\" AS \"order_id\" FROM \"raw\".\"orders\" AS \"o\"")]
    [InlineData(SqlDialect.DuckDb, "SELECT o.id AS order_id FROM raw.orders o -- trailing comment\n")]
    public void IgnoresCommentsAndPreservesQuotedStrings(SqlDialect dialect, string sql)
    {
        var result = Analyze(sql, dialect, new LineageRelationSchema("raw.orders", ["id"]));
        AssertFinding(result, "order_id", LineageConfidence.Exact, "raw.orders", "id");
    }

    [Fact]
    public void UnterminatedStringProducesDiagnosticWithoutEdges()
    {
        var result = Analyze("SELECT 'unterminated FROM raw.orders", SqlDialect.SqlServer, new LineageRelationSchema("raw.orders", ["id"]));
        var finding = Assert.Single(result.Columns);
        Assert.Equal(LineageConfidence.Unknown, finding.Confidence);
        Assert.Empty(finding.Sources);
        Assert.NotEmpty(result.Diagnostics);
    }

    [Fact]
    public void UnsupportedSetOperationDoesNotReturnPartialEdges()
    {
        var result = Analyze(
            "SELECT id FROM raw.orders UNION ALL SELECT id FROM archive.orders",
            SqlDialect.PostgreSql,
            new LineageRelationSchema("raw.orders", ["id"]),
            new LineageRelationSchema("archive.orders", ["id"]));

        var finding = Assert.Single(result.Columns);
        Assert.Equal("<statement>", finding.TargetColumn);
        Assert.Equal(LineageConfidence.Unknown, finding.Confidence);
        Assert.Empty(finding.Sources);
    }

    [Fact]
    public void ReusesContentAddressedResultWithoutChangingUnknownSemantics()
    {
        var catalog = new[] { new LineageRelationSchema("raw.orders", ["id", "amount"]) };
        const string sql = "SELECT id, amount * 2 AS doubled FROM raw.orders";
        var first = ColumnLineageAnalyzer.Analyze("analytics.target", sql, SqlDialect.PostgreSql, catalog);
        var second = ColumnLineageAnalyzer.Analyze("analytics.target", sql, SqlDialect.PostgreSql, catalog);
        Assert.Same(first, second);
        Assert.Equal(LineageConfidence.Derived, second.Columns.Single(item => item.TargetColumn == "doubled").Confidence);
    }

    [Fact]
    public void StarInsideAggregateIsUnknownInsteadOfSilentlyInvented()
    {
        var result = Analyze(
            "SELECT COUNT(*) AS row_count FROM raw.orders",
            SqlDialect.SqlServer,
            new LineageRelationSchema("raw.orders", ["id"]));

        var finding = Assert.Single(result.Columns);
        Assert.Equal("row_count", finding.TargetColumn);
        Assert.Equal(LineageConfidence.Unknown, finding.Confidence);
        Assert.Empty(finding.Sources);
        Assert.Contains("star", finding.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void LineageArtifactSeparatesEdgesFromUnknowns()
    {
        var model = new Model(
            "ambiguous_orders",
            "models/ambiguous_orders.sql",
            new Relation("analytics", "ambiguous_orders"),
            Materialization.View,
            "SELECT id, o.amount FROM [raw].[orders] o JOIN [raw].[customers] c ON o.customer_id = c.id",
            []);
        var sources = new Dictionary<string, SourceDefinition>
        {
            ["orders"] = new("orders", new Relation("raw", "orders"), Columns: ["id", "customer_id", "amount"]),
            ["customers"] = new("customers", new Relation("raw", "customers"), Columns: ["id", "name"]),
        };
        var project = new Project("sales", ".", "dev", [model], sources.ToDictionary(item => item.Key, item => item.Value.Relation), sources);
        var plan = new[] { new CompiledModel(model, model.Sql, []) };

        using var artifact = JsonDocument.Parse(ArtifactBuilder.Lineage(project, plan).Json);
        var root = artifact.RootElement;
        var edge = Assert.Single(root.GetProperty("column_edges").EnumerateArray());
        Assert.Equal("raw.orders", edge.GetProperty("from_relation").GetString());
        Assert.Equal("amount", edge.GetProperty("from_column").GetString());
        Assert.Equal("exact", edge.GetProperty("confidence").GetString());
        var unknown = Assert.Single(root.GetProperty("column_unknowns").EnumerateArray());
        Assert.Equal("id", unknown.GetProperty("column").GetString());
        Assert.Contains("ambiguous", unknown.GetProperty("reason").GetString(), StringComparison.OrdinalIgnoreCase);
        ArtifactSchemas.Validate(ArtifactSchemas.LineageFileName, root.GetRawText());
    }

    private static ColumnLineageResult Analyze(string sql, SqlDialect dialect, params LineageRelationSchema[] catalog) =>
        ColumnLineageAnalyzer.Analyze("analytics.target", sql, dialect, catalog);

    private static void AssertFinding(
        ColumnLineageResult result,
        string target,
        LineageConfidence confidence,
        string sourceRelation,
        string sourceColumn)
    {
        var finding = Assert.Single(result.Columns.Where(item => item.TargetColumn == target));
        Assert.Equal(confidence, finding.Confidence);
        var source = Assert.Single(finding.Sources);
        Assert.Equal(sourceRelation, source.Relation, ignoreCase: true);
        Assert.Equal(sourceColumn, source.Column, ignoreCase: true);
    }
}
