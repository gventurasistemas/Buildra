using System.Text;
using System.Collections.Immutable;
using DataBuildra.Adapters.Abstractions;
using DataBuildra.Core;
using DataBuildra.Jinja;
using DataBuildra.Jinja.Dbt;

namespace DataBuildra.Compiler;

public sealed record TemplateLimits
{
    public TemplateLimits(int maxExpressions = 128, int maxExpressionLength = 512, int maxMacroDepth = 16)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxExpressions, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxExpressionLength, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxMacroDepth, 1);
        MaxExpressions = maxExpressions;
        MaxExpressionLength = maxExpressionLength;
        MaxMacroDepth = maxMacroDepth;
    }

    public int MaxExpressions { get; }
    public int MaxExpressionLength { get; }
    public int MaxMacroDepth { get; }
}

public sealed class TemplateContext
{
    public TemplateContext(string path, Relation currentRelation, string target, IReadOnlyDictionary<string, Relation> models, IReadOnlyDictionary<string, Relation> sources, IReadOnlyDictionary<string, string>? variables = null, IReadOnlySet<string>? allowedEnvironmentVariables = null, Func<string, string?>? environment = null, TemplateLimits? limits = null, MacroRegistry? macros = null, string adapter = "default", IReadOnlyDictionary<string, string>? arguments = null)
    {
        Path = string.IsNullOrWhiteSpace(path) ? throw new ArgumentException("A template path is required.", nameof(path)) : path;
        CurrentRelation = currentRelation ?? throw new ArgumentNullException(nameof(currentRelation));
        Target = Identifier.Require(target);
        Models = models ?? throw new ArgumentNullException(nameof(models));
        Sources = sources ?? throw new ArgumentNullException(nameof(sources));
        Variables = variables ?? new Dictionary<string, string>(StringComparer.Ordinal);
        AllowedEnvironmentVariables = allowedEnvironmentVariables ?? new HashSet<string>(StringComparer.Ordinal);
        Environment = environment ?? System.Environment.GetEnvironmentVariable;
        Limits = limits ?? new TemplateLimits();
        Macros = macros;
        Adapter = Identifier.Require(adapter);
        Arguments = arguments ?? new Dictionary<string, string>(StringComparer.Ordinal);
    }

    public string Path { get; }
    public Relation CurrentRelation { get; }
    public string Target { get; }
    public IReadOnlyDictionary<string, Relation> Models { get; }
    public IReadOnlyDictionary<string, Relation> Sources { get; }
    public IReadOnlyDictionary<string, string> Variables { get; }
    public IReadOnlySet<string> AllowedEnvironmentVariables { get; }
    public Func<string, string?> Environment { get; }
    public TemplateLimits Limits { get; }
    public MacroRegistry? Macros { get; }
    public string Adapter { get; }
    public IReadOnlyDictionary<string, string> Arguments { get; }
}

public sealed record TemplateRenderResult(string Sql, IReadOnlyList<string> Dependencies, IReadOnlyList<string> MacroDependencies);

public static class NativeTemplateRenderer
{
    public static TemplateRenderResult Render(string template, TemplateContext context)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(context);
        return RenderInternal(template, context, 0);
    }

    private static TemplateRenderResult RenderInternal(string template, TemplateContext context, int macroDepth)
    {
        var output = new StringBuilder();
        var dependencies = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        var macroDependencies = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        var expressions = 0;
        for (var index = 0; index < template.Length;)
        {
            if (template.AsSpan(index).StartsWith("{{"))
            {
                var end = template.IndexOf("}}", index + 2, StringComparison.Ordinal);
                if (end < 0) throw Error(context, template, index, "Unclosed template expression.");
                if (++expressions > context.Limits.MaxExpressions) throw Error(context, template, index, "Template expression limit exceeded.");
                var expression = template[(index + 2)..end].Trim();
                if (expression.Length == 0 || expression.Length > context.Limits.MaxExpressionLength) throw Error(context, template, index, "Invalid template expression length.");
                output.Append(Resolve(expression, context, dependencies, macroDependencies, template, index, macroDepth));
                index = end + 2;
            }
            else if (template.AsSpan(index).StartsWith("}}") || template.AsSpan(index).StartsWith("{%") || template.AsSpan(index).StartsWith("{#"))
                throw Error(context, template, index, "Unsupported template delimiter.");
            else output.Append(template[index++]);
        }
        return new TemplateRenderResult(output.ToString(), dependencies.ToArray(), macroDependencies.ToArray());
    }

    private static string Resolve(string expression, TemplateContext context, ISet<string> dependencies, ISet<string> macroDependencies, string template, int index, int macroDepth)
    {
        if (string.Equals(expression, "this", StringComparison.Ordinal)) return context.CurrentRelation.Sql;
        if (string.Equals(expression, "target", StringComparison.Ordinal)) return context.Target;
        if (string.Equals(expression, "is_incremental()", StringComparison.Ordinal)) return "0";
        var open = expression.IndexOf('(');
        if (open < 1 || !expression.EndsWith(')')) throw Error(context, template, index, "Unsupported template expression.");
        var arguments = SplitArguments(expression[(open + 1)..^1], context, template, index);
        return expression[..open].Trim() switch
        {
            "ref" => ResolveRef(arguments, context, dependencies, template, index),
            "source" => ResolveSource(arguments, context, template, index),
            "config" => ResolveConfig(arguments, context, template, index),
            "var" => ResolveVariable(arguments, context.Variables, "var", context, template, index),
            "env_var" => ResolveEnvironmentVariable(arguments, context, template, index),
            "arg" => ResolveVariable(arguments, context.Arguments, "arg", context, template, index),
            "dispatch" => ResolveDispatch(arguments, context, dependencies, macroDependencies, template, index, macroDepth),
            var macroName => ResolveMacro(macroName, arguments, context, dependencies, macroDependencies, template, index, macroDepth)
        };
    }

    private static string ResolveDispatch(IReadOnlyList<string> arguments, TemplateContext context, ISet<string> dependencies, ISet<string> macroDependencies, string template, int index, int macroDepth)
    {
        if (arguments.Count < 1) throw Error(context, template, index, "dispatch requires a macro name.");
        var name = StringArgument(arguments[0], context, template, index);
        return ResolveMacro(name, arguments.Skip(1).ToArray(), context, dependencies, macroDependencies, template, index, macroDepth);
    }

    private static string ResolveMacro(string name, IReadOnlyList<string> values, TemplateContext context, ISet<string> dependencies, ISet<string> macroDependencies, string template, int index, int macroDepth)
    {
        if (context.Macros is null || !context.Macros.TryResolve(name, context.Adapter, out var macro)) throw Error(context, template, index, "Unsupported template expression.");
        if (macroDepth >= context.Limits.MaxMacroDepth) throw Error(context, template, index, "Macro recursion limit exceeded.");
        if (macro.Parameters.Length != values.Count) throw Error(context, template, index, $"Macro {macro.Name} expects {macro.Parameters.Length} arguments.");
        var arguments = macro.Parameters.Zip(values, (parameter, value) => new KeyValuePair<string, string>(parameter, StringArgument(value, context, template, index)))
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        var macroContext = new TemplateContext(context.Path, context.CurrentRelation, context.Target, context.Models, context.Sources, context.Variables, context.AllowedEnvironmentVariables, context.Environment, context.Limits, context.Macros, context.Adapter, arguments);
        var rendered = RenderInternal(macro.Template, macroContext, macroDepth + 1);
        dependencies.UnionWith(rendered.Dependencies);
        macroDependencies.Add(macro.Name);
        macroDependencies.UnionWith(rendered.MacroDependencies);
        return rendered.Sql;
    }

    private static string ResolveRef(IReadOnlyList<string> arguments, TemplateContext context, ISet<string> dependencies, string template, int index)
    {
        if (arguments.Count is < 1 or > 2) throw Error(context, template, index, "ref requires one name and optional version.");
        if (arguments.Count == 2) throw Error(context, template, index, "Model versions are not supported by the native starter.");
        var name = StringArgument(arguments[0], context, template, index);
        if (!context.Models.TryGetValue(name, out var relation)) throw Error(context, template, index, $"Unknown ref: {name}.");
        dependencies.Add(name);
        return relation.Sql;
    }

    private static string ResolveSource(IReadOnlyList<string> arguments, TemplateContext context, string template, int index)
    {
        if (arguments.Count != 2) throw Error(context, template, index, "source requires source and table names.");
        var source = StringArgument(arguments[0], context, template, index);
        var table = StringArgument(arguments[1], context, template, index);
        if (!context.Sources.TryGetValue(source + "." + table, out var relation)) throw Error(context, template, index, $"Unknown source: {source}.{table}.");
        return relation.Sql;
    }

    private static string ResolveConfig(IReadOnlyList<string> arguments, TemplateContext context, string template, int index)
    {
        if (arguments.Any(argument => !argument.Contains('='))) throw Error(context, template, index, "config accepts named arguments only.");
        return string.Empty;
    }

    private static string ResolveVariable(IReadOnlyList<string> arguments, IReadOnlyDictionary<string, string> values, string function, TemplateContext context, string template, int index)
    {
        if (arguments.Count is < 1 or > 2) throw Error(context, template, index, $"{function} requires a name and optional default.");
        var name = StringArgument(arguments[0], context, template, index);
        if (values.TryGetValue(name, out var value)) return value;
        if (arguments.Count == 2) return StringArgument(arguments[1], context, template, index);
        throw Error(context, template, index, $"Unknown {function}: {name}.");
    }

    private static string ResolveEnvironmentVariable(IReadOnlyList<string> arguments, TemplateContext context, string template, int index)
    {
        if (arguments.Count is < 1 or > 2) throw Error(context, template, index, "env_var requires a name and optional default.");
        var name = StringArgument(arguments[0], context, template, index);
        if (!context.AllowedEnvironmentVariables.Contains(name)) throw Error(context, template, index, $"Environment variable is not allowed: {name}.");
        var value = context.Environment(name);
        return value ?? (arguments.Count == 2 ? StringArgument(arguments[1], context, template, index) : throw Error(context, template, index, $"Environment variable is not set: {name}."));
    }

    private static IReadOnlyList<string> SplitArguments(string value, TemplateContext context, string template, int index)
    {
        if (string.IsNullOrWhiteSpace(value)) return Array.Empty<string>();
        var result = new List<string>();
        var start = 0;
        var quote = '\0';
        for (var position = 0; position < value.Length; position++)
        {
            var character = value[position];
            if (quote != '\0') { if (character == quote) quote = '\0'; continue; }
            if (character is '\'' or '"') quote = character;
            else if (character == ',') { result.Add(value[start..position].Trim()); start = position + 1; }
        }
        if (quote != '\0') throw Error(context, template, index, "Unclosed string argument.");
        result.Add(value[start..].Trim());
        return result;
    }

    private static string StringArgument(string value, TemplateContext context, string template, int index)
    {
        var trimmed = value.Trim();
        if (trimmed.Length < 2 || trimmed[0] != trimmed[^1] || trimmed[0] is not ('\'' or '"')) throw Error(context, template, index, "Template arguments must be quoted literals.");
        return trimmed[1..^1];
    }

    private static TemplateException Error(TemplateContext context, string template, int index, string message)
    {
        var line = 1;
        var column = 1;
        for (var position = 0; position < index; position++)
            if (template[position] == '\n') { line++; column = 1; } else column++;
        return new TemplateException(message, new SourceLocation(context.Path, line, column));
    }
}

public static class ModelCompiler
{
    public static IReadOnlyList<CompiledModel> Compile(Project project, IReadOnlyDictionary<string, Relation>? deferredRelations = null, string adapterName = "sqlserver", DbtJinjaCompilationOptions? compilation = null, bool allowRuntimePlanning = false, string? targetName = null)
    {
        targetName ??= project.Profile;
        var discoveryRelations = project.Models.ToDictionary(model => model.Name, model => model.Relation, StringComparer.OrdinalIgnoreCase);
        if (deferredRelations is not null)
            foreach (var (name, relation) in deferredRelations)
                if (!discoveryRelations.TryAdd(name, relation)) throw new BuildException($"Deferred relation conflicts with local model: {name}.");
        var resolvedModels = project.Models.Select(model =>
        {
            var context = new DbtJinjaContext(DbtJinjaPhase.Compile, model.Relation, new DbtJinjaTarget(targetName, adapterName), discoveryRelations, project.Sources,
                compilation?.Variables, compilation?.AllowedEnvironmentVariables, compilation?.Environment, relation => RenderRelation(relation, adapterName), configurationLayers: LayersFor(model, compilation), macros: compilation?.Macros, discoverConfiguration: true);
            var result = DbtJinjaRenderer.RenderAsync(model.Sql, model.Path, context, loader: compilation?.Macros.CreateLoader()).GetAwaiter().GetResult();
            if (!result.Render.Success) throw new BuildException(result.Render.Diagnostics.First(diagnostic => diagnostic.Severity == JinjaDiagnosticSeverity.Error).Message);
            return result.Configuration?.Apply(model) ?? model;
        }).ToArray();
        var localModels = resolvedModels.ToDictionary(model => model.Name, model => model.Relation, StringComparer.OrdinalIgnoreCase);
        var models = new Dictionary<string, Relation>(localModels, StringComparer.OrdinalIgnoreCase);
        if (deferredRelations is not null)
            foreach (var (name, relation) in deferredRelations)
                if (!models.TryAdd(name, relation)) throw new BuildException($"Deferred relation conflicts with local model: {name}.");
        var rendered = resolvedModels.ToDictionary(model => model.Name, model =>
        {
            var context = new DbtJinjaContext(DbtJinjaPhase.Compile, model.Relation, new DbtJinjaTarget(targetName, adapterName), models, project.Sources,
                compilation?.Variables, compilation?.AllowedEnvironmentVariables, compilation?.Environment, relation => RenderRelation(relation, adapterName), configurationLayers: LayersFor(model, compilation), macros: compilation?.Macros, allowRuntimePlanning: allowRuntimePlanning);
            var result = DbtJinjaRenderer.RenderAsync(model.Sql, model.Path, context, loader: compilation?.Macros.CreateLoader()).GetAwaiter().GetResult();
            if (!result.Render.Success) throw new BuildException(result.Render.Diagnostics.First(diagnostic => diagnostic.Severity == JinjaDiagnosticSeverity.Error).Message);
            var effectiveModel = result.Configuration?.Apply(model) ?? model;
            var sql = NormalizeSelectSql(result.Render.Output, effectiveModel.Name);
            return new CompiledModel(effectiveModel, sql, result.ModelDependencies);
        }, StringComparer.OrdinalIgnoreCase);
        return resolvedModels.Select(model => ExpandEphemeral(rendered[model.Name], rendered, new HashSet<string>(StringComparer.OrdinalIgnoreCase), adapterName)).ToArray();
    }

    private static ImmutableArray<DbtJinjaConfigLayer> LayersFor(Model model, DbtJinjaCompilationOptions? compilation) =>
        compilation is not null && compilation.ModelConfigurationLayers.TryGetValue(model.Name, out var layers) ? layers : [];

    /// <summary>Renders models with an open adapter session so dbt runtime functions observe the actual catalog.</summary>
    public static async Task<IReadOnlyList<CompiledModel>> CompileRuntimeAsync(Project project, IDataBuildraAdapter adapter, string targetName, bool fullRefresh = false, IReadOnlySet<string>? selectedModels = null, DbtJinjaCompilationOptions? compilation = null, IReadOnlyList<CompiledModel>? preparedPlan = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(adapter);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetName);
        await using var session = await adapter.OpenSessionAsync(cancellationToken);
        var models = preparedPlan is not null
            ? preparedPlan.ToDictionary(model => model.Model.Name, model => model.Model.Relation, StringComparer.OrdinalIgnoreCase)
            : project.Models.ToDictionary(model => model.Name, model => model.Relation, StringComparer.OrdinalIgnoreCase);
        var rendered = new Dictionary<string, CompiledModel>(StringComparer.OrdinalIgnoreCase);
        var requested = project.Models.Where(model => selectedModels is null || selectedModels.Contains(model.Name)).ToArray();
        var runtimeNames = requested.Select(model => model.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (selectedModels is not null)
        {
            var preparedByName = preparedPlan?.ToDictionary(model => model.Model.Name, StringComparer.OrdinalIgnoreCase);
            var pending = new Queue<string>(runtimeNames);
            while (pending.Count > 0)
            {
                var name = pending.Dequeue();
                if (preparedByName is null || !preparedByName.TryGetValue(name, out var prepared))
                {
                    runtimeNames.UnionWith(project.Models.Select(model => model.Name));
                    break;
                }

                foreach (var dependency in prepared.Dependencies)
                    if (runtimeNames.Add(dependency)) pending.Enqueue(dependency);
            }
        }
        var runtimeModels = project.Models.Where(model => runtimeNames.Contains(model.Name)).ToArray();

        foreach (var original in runtimeModels)
        {
            cancellationToken.ThrowIfCancellationRequested();
            // Resolve inline configuration offline first: it must influence is_incremental(), but must not query the database.
            var discovery = new DbtJinjaContext(DbtJinjaPhase.Compile, original.Relation, new DbtJinjaTarget(targetName, adapter.Name), models, project.Sources, compilation?.Variables, compilation?.AllowedEnvironmentVariables, compilation?.Environment, relation => RenderRelation(relation, adapter.Name), configurationLayers: LayersFor(original, compilation), macros: compilation?.Macros, discoverConfiguration: true);
            var discovered = await DbtJinjaRenderer.RenderAsync(original.Sql, original.Path, discovery, loader: compilation?.Macros.CreateLoader(), cancellationToken: cancellationToken);
            EnsureSuccess(discovered);
            var model = discovered.Configuration?.Apply(original) ?? original;
            var relation = await session.GetRelationAsync(new AdapterRelation(model.Relation.Schema, model.Relation.Name), cancellationToken);
            var existsAsTable = relation?.Kind == CatalogRelationKind.Table;
            var refresh = fullRefresh || model.Incremental?.FullRefresh == true;
            var runtime = new DbtJinjaContext(
                DbtJinjaPhase.Execute,
                model.Relation,
                new DbtJinjaTarget(targetName, adapter.Name),
                models,
                project.Sources,
                compilation?.Variables, compilation?.AllowedEnvironmentVariables, compilation?.Environment, renderRelation: relation => RenderRelation(relation, adapter.Name), configurationLayers: LayersFor(model, compilation), macros: compilation?.Macros,
                currentMaterialization: model.Materialization,
                currentRelationExists: existsAsTable,
                fullRefresh: refresh,
                runQuery: (sql, token) => QueryAsJinjaValueAsync(session, sql, token));
            var result = await DbtJinjaRenderer.RenderAsync(model.Sql, model.Path, runtime, loader: compilation?.Macros.CreateLoader(), cancellationToken: cancellationToken);
            EnsureSuccess(result);
            var effectiveModel = result.Configuration?.Apply(model) ?? model;
            rendered.Add(effectiveModel.Name, new CompiledModel(effectiveModel, NormalizeSelectSql(result.Render.Output, effectiveModel.Name), result.ModelDependencies));
        }

        return requested.Select(model => ExpandEphemeral(rendered[model.Name], rendered, new HashSet<string>(StringComparer.OrdinalIgnoreCase), adapter.Name)).ToArray();
    }

    private static void EnsureSuccess(DbtJinjaRenderResult result)
    {
        if (!result.Render.Success)
            throw new BuildException(result.Render.Diagnostics.First(diagnostic => diagnostic.Severity == JinjaDiagnosticSeverity.Error).Message);
    }

    private static async Task<JinjaValue> QueryAsJinjaValueAsync(IAdapterSession session, string sql, CancellationToken cancellationToken)
    {
        var rows = await session.QueryAsync(new AdapterCommand(sql, ImmutableArray<AdapterParameter>.Empty), cancellationToken);
        return JinjaValue.From(rows.Select(row => JinjaValue.From(row.Values.ToDictionary(pair => pair.Key, pair => ToJinjaValue(pair.Value), StringComparer.Ordinal))));
    }

    private static JinjaValue ToJinjaValue(object? value) => value switch
    {
        null or DBNull => JinjaValue.None,
        bool boolean => JinjaValue.From(boolean),
        byte number => JinjaValue.From((long)number),
        short number => JinjaValue.From((long)number),
        int number => JinjaValue.From((long)number),
        long number => JinjaValue.From(number),
        float number => JinjaValue.From((double)number),
        double number => JinjaValue.From(number),
        decimal number => JinjaValue.From((double)number),
        string text => JinjaValue.From(text),
        char character => JinjaValue.From(character.ToString()),
        DateTime time => JinjaValue.From(time.ToUniversalTime().ToString("O", System.Globalization.CultureInfo.InvariantCulture)),
        DateTimeOffset time => JinjaValue.From(time.ToUniversalTime().ToString("O", System.Globalization.CultureInfo.InvariantCulture)),
        _ => throw new BuildException($"Query returned unsupported runtime value type: {value.GetType().Name}.")
    };

    private static string NormalizeSelectSql(string sql, string modelName)
    {
        return SqlSourceParser.Parse(sql, modelName).Sql;
    }

    private static string RenderRelation(Relation relation, string adapterName) => string.Equals(adapterName, "sqlserver", StringComparison.OrdinalIgnoreCase)
        ? relation.Sql
        : $"\"{Identifier.Require(relation.Schema)}\".\"{Identifier.Require(relation.Name)}\"";

    private static bool ContainsStatementTerminator(string sql)
    {
        var quote = '\0';
        var lineComment = false;
        var blockComment = false;
        for (var index = 0; index < sql.Length; index++)
        {
            var current = sql[index];
            if (lineComment) { if (current is '\r' or '\n') lineComment = false; continue; }
            if (blockComment) { if (current == '*' && index + 1 < sql.Length && sql[index + 1] == '/') { blockComment = false; index++; } continue; }
            if (quote != '\0') { if (current == quote && (index + 1 >= sql.Length || sql[index + 1] != quote)) quote = '\0'; else if (current == quote) index++; continue; }
            if (current == '-' && index + 1 < sql.Length && sql[index + 1] == '-') { lineComment = true; index++; continue; }
            if (current == '/' && index + 1 < sql.Length && sql[index + 1] == '*') { blockComment = true; index++; continue; }
            if (current is '\'' or '"') { quote = current; continue; }
            if (current == ';') return true;
        }
        return false;
    }

    private static CompiledModel ExpandEphemeral(CompiledModel node, Dictionary<string, CompiledModel> nodes, ISet<string> active, string adapterName)
    {
        var ctes = new List<(string Name, string Sql)>();
        foreach (var dependency in node.Dependencies)
            Visit(dependency, nodes, active, ctes, adapterName);
        if (ctes.Count == 0)
            return node;

        var sql = node.Sql;
        foreach (var cte in ctes)
            sql = sql.Replace(RenderRelation(nodes[cte.Name].Model.Relation, adapterName), QuoteCte(cte.Name, adapterName), StringComparison.OrdinalIgnoreCase);
        var prefix = string.Join(",\n", ctes.Select(cte => $"{QuoteCte(cte.Name, adapterName)} AS (\n{cte.Sql}\n)"));
        var body = sql.StartsWith("WITH", StringComparison.OrdinalIgnoreCase) ? sql[4..].TrimStart() : sql;
        var separator = sql.StartsWith("WITH", StringComparison.OrdinalIgnoreCase) ? ",\n" : "\n";
        return node with { Sql = $"WITH {prefix}{separator}{body}" };
    }

    private static void Visit(string name, Dictionary<string, CompiledModel> nodes, ISet<string> active, ICollection<(string Name, string Sql)> ctes, string adapterName)
    {
        if (!nodes.TryGetValue(name, out var dependency) || dependency.Model.Materialization != Materialization.Ephemeral)
            return;
        if (ctes.Any(cte => string.Equals(cte.Name, name, StringComparison.OrdinalIgnoreCase)))
            return;
        if (!active.Add(name))
            throw new BuildException($"Ephemeral dependency cycle: {name}");

        foreach (var parent in dependency.Dependencies)
            Visit(parent, nodes, active, ctes, adapterName);
        var sql = dependency.Sql;
        foreach (var cte in ctes)
            sql = sql.Replace(RenderRelation(nodes[cte.Name].Model.Relation, adapterName), QuoteCte(cte.Name, adapterName), StringComparison.OrdinalIgnoreCase);
        ctes.Add((name, sql));
        active.Remove(name);
    }
    private static string QuoteCte(string name, string adapterName) => string.Equals(adapterName, "sqlserver", StringComparison.OrdinalIgnoreCase) ? Identifier.Quote(name) : $"\"{Identifier.Require(name)}\"";
}
