using System.Collections.Immutable;
using DataBuildra.Adapters.Abstractions;
using DataBuildra.Core;

namespace DataBuildra.Advanced;

#pragma warning disable CA1720 // The public discriminators intentionally mirror SQL/.NET scalar names.
public enum TypedValueKind { String, Date, Boolean, Integer, Decimal }

public sealed record TypedValue(TypedValueKind Kind, object Value)
{
    public bool HasValidRuntimeType => Kind switch
    {
        TypedValueKind.String => Value is string,
        TypedValueKind.Date => Value is DateOnly,
        TypedValueKind.Boolean => Value is bool,
        TypedValueKind.Integer => Value is long,
        TypedValueKind.Decimal => Value is decimal,
        _ => false
    };
    public static TypedValue String(string value) => new(TypedValueKind.String, value ?? throw new ArgumentNullException(nameof(value)));
    public static TypedValue Date(DateOnly value) => new(TypedValueKind.Date, value);
    public static TypedValue Boolean(bool value) => new(TypedValueKind.Boolean, value);
    public static TypedValue Integer(long value) => new(TypedValueKind.Integer, value);
    public static TypedValue Decimal(decimal value) => new(TypedValueKind.Decimal, value);
}
#pragma warning restore CA1720

public enum JoinCardinality { OneToOne, ManyToOne, OneToMany, ManyToMany }
public enum MetricAggregation { Sum, Count, Min, Max, Average }
public enum MetricFilterOperator { Equal }

public sealed record SemanticDimension(string Name, string Column, string? Join = null)
{
    public string Name { get; } = Identifier.Require(Name);
    public string Column { get; } = Identifier.Require(Column);
    public string? Join { get; } = Join is null ? null : Identifier.Require(Join);
}

public sealed record SemanticMeasure(string Name, string Column, MetricAggregation Aggregation)
{
    public string Name { get; } = Identifier.Require(Name);
    public string Column { get; } = Identifier.Require(Column);
}

public sealed record SemanticJoin(string Name, AdapterRelation Relation, string LeftColumn, string RightColumn, JoinCardinality Cardinality)
{
    public string Name { get; } = Identifier.Require(Name);
    public AdapterRelation Relation { get; } = Relation ?? throw new ArgumentNullException(nameof(Relation));
    public string LeftColumn { get; } = Identifier.Require(LeftColumn);
    public string RightColumn { get; } = Identifier.Require(RightColumn);
}

public sealed record SemanticModelDefinition(
    string Name,
    AdapterRelation Relation,
    IReadOnlyList<string> PrimaryKey,
    IReadOnlyList<SemanticDimension> Dimensions,
    IReadOnlyList<SemanticMeasure> Measures,
    IReadOnlyList<SemanticJoin> Joins)
{
    public string Name { get; } = Identifier.Require(Name);
    public AdapterRelation Relation { get; } = Relation ?? throw new ArgumentNullException(nameof(Relation));
}

public sealed record MetricDefinition(string Name, string Model, string Measure)
{
    public string Name { get; } = Identifier.Require(Name);
    public string Model { get; } = Identifier.Require(Model);
    public string Measure { get; } = Identifier.Require(Measure);
}

public sealed record MetricFilter(string Dimension, MetricFilterOperator Operator, TypedValue Value)
{
    public string Dimension { get; } = Identifier.Require(Dimension);
    public TypedValue Value { get; } = Value ?? throw new ArgumentNullException(nameof(Value));
}

public sealed record MetricQuery(string Metric, IReadOnlyList<string> GroupBy, IReadOnlyList<MetricFilter> Filters)
{
    public string Metric { get; } = Identifier.Require(Metric);
}

public static class MetricSqlCompiler
{
    public static AdapterCommand Compile(SemanticModelDefinition model, MetricDefinition metric, MetricQuery query, IAdapterDialect dialect)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(metric);
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(dialect);
        if (!string.Equals(model.Name, metric.Model, StringComparison.Ordinal) || !string.Equals(metric.Name, query.Metric, StringComparison.Ordinal))
            throw new BuildException("Metric query does not match the semantic model.");
        var measure = model.Measures.SingleOrDefault(item => string.Equals(item.Name, metric.Measure, StringComparison.Ordinal))
            ?? throw new BuildException($"Measure '{metric.Measure}' is not declared.");
        var dimensions = model.Dimensions.ToDictionary(item => item.Name, StringComparer.Ordinal);
        var joins = model.Joins.ToDictionary(item => item.Name, StringComparer.Ordinal);
        var usedDimensions = query.GroupBy.Concat(query.Filters.Select(filter => filter.Dimension)).Distinct(StringComparer.Ordinal)
            .Select(name => dimensions.TryGetValue(name, out var dimension) ? dimension : throw new BuildException($"Dimension '{name}' is not declared."))
            .ToArray();
        var usedJoins = usedDimensions.Where(dimension => dimension.Join is not null).Select(dimension => joins[dimension.Join!]).Distinct().ToArray();
        if (usedJoins.Any(join => join.Cardinality is JoinCardinality.OneToMany or JoinCardinality.ManyToMany))
            throw new BuildException("Metric query would create a fan-out join.");

        var select = new List<string> { $"{Aggregate(measure.Aggregation)}(t0.{dialect.QuoteIdentifier(measure.Column)}) AS {dialect.QuoteIdentifier(metric.Name)}" };
        select.AddRange(query.GroupBy.Select(name =>
        {
            var dimension = dimensions[name];
            return $"{Alias(dimension)}.{dialect.QuoteIdentifier(dimension.Column)} AS {dialect.QuoteIdentifier(dimension.Name)}";
        }));
        var sql = $"SELECT {string.Join(", ", select)} FROM {dialect.RenderRelation(model.Relation)} AS t0";
        foreach (var join in usedJoins)
            sql += $" INNER JOIN {dialect.RenderRelation(join.Relation)} AS j{Array.IndexOf(usedJoins, join)} ON t0.{dialect.QuoteIdentifier(join.LeftColumn)} = j{Array.IndexOf(usedJoins, join)}.{dialect.QuoteIdentifier(join.RightColumn)}";

        var parameters = ImmutableArray.CreateBuilder<AdapterParameter>();
        if (query.Filters.Count > 0)
        {
            var predicates = new List<string>();
            for (var index = 0; index < query.Filters.Count; index++)
            {
                var filter = query.Filters[index];
                var dimension = dimensions[filter.Dimension];
                if (filter.Operator != MetricFilterOperator.Equal) throw new BuildException("Unsupported metric filter operator.");
                if (!filter.Value.HasValidRuntimeType) throw new BuildException("Metric filter has an invalid value type.");
                predicates.Add($"{Alias(dimension)}.{dialect.QuoteIdentifier(dimension.Column)} = @p{index}");
                parameters.Add(new AdapterParameter($"p{index}", filter.Value.Value));
            }
            sql += $" WHERE {string.Join(" AND ", predicates)}";
        }
        if (query.GroupBy.Count > 0)
            sql += $" GROUP BY {string.Join(", ", query.GroupBy.Select(name => { var dimension = dimensions[name]; return $"{Alias(dimension)}.{dialect.QuoteIdentifier(dimension.Column)}"; }))}";
        return new AdapterCommand(sql, parameters.ToImmutable());

        string Alias(SemanticDimension dimension) => dimension.Join is null ? "t0" : $"j{Array.IndexOf(usedJoins, joins[dimension.Join])}";
    }

    private static string Aggregate(MetricAggregation aggregation) => aggregation switch
    {
        MetricAggregation.Sum => "SUM",
        MetricAggregation.Count => "COUNT",
        MetricAggregation.Min => "MIN",
        MetricAggregation.Max => "MAX",
        MetricAggregation.Average => "AVG",
        _ => throw new BuildException("Unsupported metric aggregation.")
    };
}

public sealed record ProcedureParameterDefinition(string Name, TypedValueKind Kind, bool Required)
{
    public string Name { get; } = Identifier.Require(Name);
}

public sealed record ProcedureDefinition(AdapterRelation Relation, IReadOnlyList<NodeId> Dependencies, IReadOnlyList<ProcedureParameterDefinition> Parameters)
{
    public AdapterRelation Relation { get; } = Relation ?? throw new ArgumentNullException(nameof(Relation));
}

public sealed record AdvancedExecutionPolicy(bool AllowProcedures, bool AllowExtensions)
{
    public static AdvancedExecutionPolicy DenyAll { get; } = new(false, false);
}

public sealed record ProcedurePlan(AdapterCommand Command, ImmutableArray<NodeId> Dependencies)
{
    public ImmutableArray<AdapterParameter> Parameters => Command.Parameters;
}

public static class ProcedurePlanner
{
    public static ProcedurePlan Plan(ProcedureDefinition definition, ImmutableDictionary<string, TypedValue> arguments, AdvancedExecutionPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(policy);
        if (!policy.AllowProcedures) throw new BuildException("Procedure execution is disabled by policy.");
        var declared = definition.Parameters.ToDictionary(parameter => parameter.Name, StringComparer.OrdinalIgnoreCase);
        if (arguments.Keys.Any(name => !declared.ContainsKey(name))) throw new BuildException("Procedure arguments include an undeclared parameter.");
        var parameters = ImmutableArray.CreateBuilder<AdapterParameter>();
        var assignments = new List<string>();
        var position = 0;
        foreach (var parameter in definition.Parameters)
        {
            if (!arguments.TryGetValue(parameter.Name, out var value))
            {
                if (parameter.Required) throw new BuildException($"Required procedure parameter '{parameter.Name}' is missing.");
                continue;
            }
            if (value.Kind != parameter.Kind || !value.HasValidRuntimeType) throw new BuildException($"Procedure parameter '{parameter.Name}' has an invalid type.");
            assignments.Add($"@{parameter.Name} = @p{position}");
            parameters.Add(new AdapterParameter($"p{position++}", value.Value));
        }
        return new ProcedurePlan(new AdapterCommand($"EXEC {Render(definition.Relation)} {string.Join(", ", assignments)}", parameters.ToImmutable()), definition.Dependencies.ToImmutableArray());
    }

    private static string Render(AdapterRelation relation) => $"[{relation.Schema}].[{relation.Name}]";
}

public static class ProcedureExecutor
{
    public static async Task<AdapterCommandResult> ExecuteAsync(
        IDataBuildraAdapter adapter,
        ProcedureDefinition definition,
        ImmutableDictionary<string, TypedValue> arguments,
        AdvancedExecutionPolicy policy,
        IReadOnlyCollection<NodeId> completedDependencies,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(adapter);
        ArgumentNullException.ThrowIfNull(completedDependencies);
        cancellationToken.ThrowIfCancellationRequested();
        var plan = ProcedurePlanner.Plan(definition, arguments, policy);
        if (!string.Equals(adapter.Name, "sqlserver", StringComparison.OrdinalIgnoreCase))
            throw new BuildException("Procedure execution supports only SQL Server.");
        var completed = completedDependencies.ToHashSet();
        if (plan.Dependencies.Any(dependency => !completed.Contains(dependency)))
            throw new BuildException("Procedure dependencies must complete before execution.");
        await using var session = await adapter.OpenSessionAsync(cancellationToken);
        return await session.ExecuteAsync(plan.Command, cancellationToken);
    }
}
