using DataBuildra.Jinja;
using Xunit;

namespace DataBuildra.Jinja.Tests;

public sealed class JinjaParserTests
{
    [Fact]
    public void ParsesDeterministicExpressionPrecedence()
    {
        var result = JinjaParser.Parse(new JinjaTemplateSource("expr.sql", "{{ 1 + 2 * 3 }}"));

        Assert.Empty(result.Diagnostics);
        var output = Assert.IsType<JinjaOutputNode>(Assert.Single(result.Template.Nodes));
        var add = Assert.IsType<JinjaBinaryExpression>(output.Expression);
        Assert.Equal("+", add.Operator);
        Assert.IsType<JinjaLiteralExpression>(add.Left);
        var multiply = Assert.IsType<JinjaBinaryExpression>(add.Right);
        Assert.Equal("*", multiply.Operator);
    }

    [Fact]
    public void ParsesCallsMemberAccessIndexesAndNestedBlocks()
    {
        var source = new JinjaTemplateSource("blocks.sql", "{% if user.active %}{{ fn(user.items[0]) }}{% elif admin %}yes{% else %}no{% endif %}");
        var result = JinjaParser.Parse(source);

        Assert.Empty(result.Diagnostics);
        var conditional = Assert.IsType<JinjaIfNode>(Assert.Single(result.Template.Nodes));
        Assert.Equal(2, conditional.Branches.Length);
        Assert.Single(conditional.ElseBody);
        var output = Assert.IsType<JinjaOutputNode>(Assert.Single(conditional.Branches[0].Body));
        var call = Assert.IsType<JinjaCallExpression>(output.Expression);
        Assert.IsType<JinjaIndexExpression>(Assert.Single(call.Arguments).Value);
    }

    [Fact]
    public void ReportsUnexpectedClosingTagWithLocation()
    {
        var result = JinjaParser.Parse(new JinjaTemplateSource("invalid.sql", "{% endif %}"));

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("JINJA2001", diagnostic.Code);
        Assert.Equal(1, diagnostic.Span!.Line);
        Assert.False(result.Success);
    }

    [Fact]
    public void EnforcesConfiguredParseDepth()
    {
        var options = new JinjaEnvironmentOptions(limits: new JinjaExecutionLimits(maxTemplateDepth: 2));
        var result = JinjaParser.Parse(new JinjaTemplateSource("deep.sql", "{% if a %}{% if b %}{% if c %}x{% endif %}{% endif %}{% endif %}"), options);

        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "JINJA2002");
    }

    [Fact]
    public void ParsesSetAndForElseBlocks()
    {
        var result = JinjaParser.Parse(new JinjaTemplateSource("flow.sql", "{% set total = 1 + 2 %}{% for item in items %}{{ item }}{% else %}empty{% endfor %}"));

        Assert.Empty(result.Diagnostics);
        Assert.IsType<JinjaSetNode>(result.Template.Nodes[0]);
        var loop = Assert.IsType<JinjaForNode>(result.Template.Nodes[1]);
        Assert.Equal("item", loop.Target);
        Assert.Single(loop.Body);
        Assert.Single(loop.ElseBody);
    }

    [Fact]
    public void ProducesStructurallyDeterministicAst()
    {
        var source = new JinjaTemplateSource("stable.sql", "{% set value = 2 %}{{ value * 3 }}");

        var first = JinjaParser.Parse(source);
        var second = JinjaParser.Parse(source);

        Assert.Empty(first.Diagnostics);
        Assert.Equal(first.Template.Nodes.Select(node => node.ToString()), second.Template.Nodes.Select(node => node.ToString()));
    }

    [Fact]
    public void ParsesInlineConfigWithNamedArgumentsAsAStatement()
    {
        var result = JinjaParser.Parse(new JinjaTemplateSource("config.sql", "{% config(materialized='table', enabled=true) %}select 1"));

        Assert.Empty(result.Diagnostics);
        var statement = Assert.IsType<JinjaExpressionStatementNode>(result.Template.Nodes[0]);
        var call = Assert.IsType<JinjaCallExpression>(statement.Expression);
        Assert.Equal("config", Assert.IsType<JinjaNameExpression>(call.Target).Name);
        Assert.Equal("materialized", call.Arguments[0].Name);
        Assert.Equal("enabled", call.Arguments[1].Name);
    }
}
