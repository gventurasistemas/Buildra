using System.Collections.Immutable;
using DataBuildra.Core;

namespace DataBuildra.Jinja.Dbt;

public enum DbtJinjaPhase { Parse, Compile, Execute }

public sealed record DbtJinjaTarget(string Name, string Adapter)
{
    public string Name { get; } = Identifier.Require(Name);
    public string Adapter { get; } = Identifier.Require(Adapter);
}

/// <summary>Immutable host-supplied inputs that may cross into an imported dbt template.</summary>
public sealed class DbtJinjaCompilationOptions
{
    public DbtJinjaCompilationOptions(IReadOnlyDictionary<string, string>? variables = null, IReadOnlySet<string>? allowedEnvironmentVariables = null, Func<string, string?>? environment = null, DbtMacroRegistry? macros = null, IReadOnlyDictionary<string, IReadOnlyList<DbtJinjaConfigLayer>>? modelConfigurationLayers = null)
    {
        Variables = (variables ?? new Dictionary<string, string>(StringComparer.Ordinal)).ToImmutableDictionary(StringComparer.Ordinal);
        AllowedEnvironmentVariables = (allowedEnvironmentVariables ?? new HashSet<string>(StringComparer.Ordinal)).ToImmutableHashSet(StringComparer.Ordinal);
        Environment = environment ?? System.Environment.GetEnvironmentVariable;
        Macros = macros ?? DbtMacroRegistry.Empty;
        ModelConfigurationLayers = (modelConfigurationLayers ?? new Dictionary<string, IReadOnlyList<DbtJinjaConfigLayer>>(StringComparer.Ordinal))
            .ToImmutableDictionary(pair => Identifier.Require(pair.Key), pair => pair.Value.ToImmutableArray(), StringComparer.OrdinalIgnoreCase);
    }

    public ImmutableDictionary<string, string> Variables { get; }
    public ImmutableHashSet<string> AllowedEnvironmentVariables { get; }
    public Func<string, string?> Environment { get; }
    public DbtMacroRegistry Macros { get; }
    /// <summary>Declarative project/path configuration layers, indexed by model name.</summary>
    public ImmutableDictionary<string, ImmutableArray<DbtJinjaConfigLayer>> ModelConfigurationLayers { get; }
}

public sealed class DbtJinjaContext
{
    public DbtJinjaContext(
        DbtJinjaPhase phase,
        Relation currentRelation,
        DbtJinjaTarget target,
        IReadOnlyDictionary<string, Relation> models,
        IReadOnlyDictionary<string, Relation> sources,
        IReadOnlyDictionary<string, string>? variables = null,
        IReadOnlySet<string>? allowedEnvironmentVariables = null,
        Func<string, string?>? environment = null,
        Func<Relation, string>? renderRelation = null,
        IReadOnlyList<DbtJinjaConfigLayer>? configurationLayers = null,
        DbtMacroRegistry? macros = null,
        Action<string, bool>? log = null,
        Materialization currentMaterialization = Materialization.View,
        bool currentRelationExists = false,
        bool fullRefresh = false,
        Func<string, CancellationToken, Task<JinjaValue>>? runQuery = null,
        bool discoverConfiguration = false,
        bool allowRuntimePlanning = false)
    {
        CurrentRelation = currentRelation ?? throw new ArgumentNullException(nameof(currentRelation));
        Target = target ?? throw new ArgumentNullException(nameof(target));
        Phase = phase;
        Models = Copy(models);
        Sources = Copy(sources);
        Variables = Copy(variables ?? new Dictionary<string, string>(StringComparer.Ordinal));
        AllowedEnvironmentVariables = (allowedEnvironmentVariables ?? new HashSet<string>(StringComparer.Ordinal)).ToImmutableHashSet(StringComparer.Ordinal);
        Environment = environment ?? System.Environment.GetEnvironmentVariable;
        RenderRelation = renderRelation ?? (relation => relation.Sql);
        ConfigurationLayers = (configurationLayers ?? []).ToImmutableArray();
        Macros = macros;
        Log = log ?? ((_, _) => { });
        CurrentMaterialization = currentMaterialization;
        CurrentRelationExists = currentRelationExists;
        FullRefresh = fullRefresh;
        RunQuery = runQuery;
        DiscoverConfiguration = discoverConfiguration;
        AllowRuntimePlanning = allowRuntimePlanning;
    }

    public DbtJinjaPhase Phase { get; }
    public Relation CurrentRelation { get; }
    public DbtJinjaTarget Target { get; }
    public ImmutableDictionary<string, Relation> Models { get; }
    public ImmutableDictionary<string, Relation> Sources { get; }
    public ImmutableDictionary<string, string> Variables { get; }
    public ImmutableHashSet<string> AllowedEnvironmentVariables { get; }
    public Func<string, string?> Environment { get; }
    public Func<Relation, string> RenderRelation { get; }
    public ImmutableArray<DbtJinjaConfigLayer> ConfigurationLayers { get; }
    public DbtMacroRegistry? Macros { get; }
    public Action<string, bool> Log { get; }
    public Materialization CurrentMaterialization { get; }
    public bool CurrentRelationExists { get; }
    public bool FullRefresh { get; }
    public Func<string, CancellationToken, Task<JinjaValue>>? RunQuery { get; }
    /// <summary>Internal first pass used only to resolve inline configuration before runtime rendering.</summary>
    public bool DiscoverConfiguration { get; }
    public bool AllowRuntimePlanning { get; }

    private static ImmutableDictionary<string, TValue> Copy<TValue>(IReadOnlyDictionary<string, TValue> values) =>
        values?.ToImmutableDictionary(StringComparer.Ordinal) ?? throw new ArgumentNullException(nameof(values));
}

public sealed record DbtJinjaRenderResult(
    JinjaVmResult Render,
    ImmutableArray<string> ModelDependencies,
    ImmutableArray<string> SourceDependencies,
    DbtJinjaResolvedConfig? Configuration);

public static class DbtJinjaRenderer
{
    public static JinjaCompilationCache CompilationCache { get; } = new(256);

    public static async Task<DbtJinjaRenderResult> RenderAsync(string template, string templateName, DbtJinjaContext context, JinjaExecutionLimits? limits = null, IJinjaTemplateLoader? loader = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(context);
        var parsed = CompilationCache.Parse(templateName, template, new JinjaEnvironmentOptions(limits: limits));
        if (!parsed.Success) return new(new JinjaVmResult(string.Empty, parsed.Diagnostics), [], [], null);

        var modelDependencies = new SortedSet<string>(StringComparer.Ordinal);
        var sourceDependencies = new SortedSet<string>(StringComparer.Ordinal);
        var inlineConfiguration = new List<DbtJinjaConfigLayer>();
        var builtins = JinjaBuiltins.Create()
            .WithFunction("ref", arguments => ResolveRef(arguments, context, modelDependencies))
            .WithFunction("source", arguments => ResolveSource(arguments, context, sourceDependencies))
            .WithFunction("var", arguments => ResolveVariable(arguments, context))
            .WithFunction("env_var", arguments => ResolveEnvironmentVariable(arguments, context))
            .WithFunction("is_incremental", arguments => IsIncremental(arguments, context))
            .WithFunction("run_query", arguments => RunQuery(arguments, context, cancellationToken))
            .WithFunction("log", arguments => WriteLog(arguments, context))
            .WithFunction("return", Return)
            .WithNamedFunction("config", (arguments, names) => CaptureConfiguration(arguments, names, inlineConfiguration));
        var globals = new Dictionary<string, JinjaValue>(StringComparer.Ordinal)
        {
            ["this"] = JinjaValue.From(context.RenderRelation(context.CurrentRelation)),
            ["target"] = JinjaValue.From(new Dictionary<string, JinjaValue>(StringComparer.Ordinal)
            {
                ["name"] = JinjaValue.From(context.Target.Name),
                ["type"] = JinjaValue.From(context.Target.Adapter)
            }),
            ["execute"] = JinjaValue.From(context.Phase == DbtJinjaPhase.Execute)
        };
        globals["adapter"] = JinjaValue.From(new Dictionary<string, JinjaValue>(StringComparer.Ordinal)
        {
            ["dispatch"] = JinjaValue.FromCallable((context.Macros ?? DbtMacroRegistry.Empty).CreateDispatcher(context, limits, cancellationToken))
        });
        globals["exceptions"] = JinjaValue.From(new Dictionary<string, JinjaValue>(StringComparer.Ordinal)
        {
            ["raise_compiler_error"] = JinjaValue.FromCallable(new ExceptionCallable(false, context)),
            ["warn"] = JinjaValue.FromCallable(new ExceptionCallable(true, context))
        });
        foreach (var macro in (context.Macros ?? DbtMacroRegistry.Empty).Templates.Where(static macro => string.Equals(macro.Package, "project", StringComparison.OrdinalIgnoreCase)))
            globals.TryAdd(macro.Name, JinjaValue.FromCallable((context.Macros ?? DbtMacroRegistry.Empty).CreateCallable(macro, context, limits, cancellationToken)));
        foreach (var package in (context.Macros ?? DbtMacroRegistry.Empty).Templates.Where(static macro => !string.Equals(macro.Package, "project", StringComparison.OrdinalIgnoreCase)).GroupBy(static macro => macro.Package, StringComparer.OrdinalIgnoreCase))
        {
            if (!IsTemplateIdentifier(package.Key)) continue;
            globals.TryAdd(package.Key, JinjaValue.From(package.ToDictionary(macro => macro.Name, macro => JinjaValue.FromCallable((context.Macros ?? DbtMacroRegistry.Empty).CreateCallable(macro, context, limits, cancellationToken)), StringComparer.Ordinal)));
        }
        var bytecode = CompilationCache.TryGetBytecode(templateName, template, out var cachedBytecode)
            ? cachedBytecode
            : JinjaBytecodeCompiler.Compile(parsed.Template);
        JinjaStatementExecutor statementExecutor = async (_, body, variables, token) =>
        {
            if (context.DiscoverConfiguration || context.AllowRuntimePlanning) return;
            if (context.Phase != DbtJinjaPhase.Execute) throw new JinjaValueException("statement is only available during execution.");
            if (context.RunQuery is null) throw new JinjaValueException("No query executor is configured for this execution.");
            var statement = await JinjaVirtualMachine.ExecuteAsync(JinjaBytecodeCompiler.Compile(new JinjaTemplate(body)), variables, limits, builtins, cancellationToken: token);
            if (!statement.Success) throw new JinjaValueException(statement.Diagnostics.First(diagnostic => diagnostic.Severity == JinjaDiagnosticSeverity.Error).Message);
            await context.RunQuery(statement.Output, token);
        };
        var render = loader is null
            ? await JinjaVirtualMachine.ExecuteAsync(bytecode, globals, limits, builtins, statementExecutor, cancellationToken)
            : await JinjaVirtualMachine.RenderAsync(new JinjaTemplateSource(templateName, template), loader, globals, limits, builtins, statementExecutor, cancellationToken);
        var configurationLayers = context.ConfigurationLayers.Concat(inlineConfiguration).ToArray();
        var configuration = render.Success && configurationLayers.Length != 0 ? DbtJinjaConfigResolver.Resolve(context.CurrentRelation, configurationLayers) : null;
        return new(render, modelDependencies.ToImmutableArray(), sourceDependencies.ToImmutableArray(), configuration);
    }

    private static JinjaValue ResolveRef(IReadOnlyList<JinjaValue> arguments, DbtJinjaContext context, SortedSet<string> dependencies)
    {
        var name = OneText("ref", arguments);
        if (!context.Models.TryGetValue(name, out var relation)) throw new JinjaValueException($"Unknown ref: {name}.");
        dependencies.Add(name);
        return JinjaValue.From(context.RenderRelation(relation));
    }

    private static JinjaValue ResolveSource(IReadOnlyList<JinjaValue> arguments, DbtJinjaContext context, SortedSet<string> dependencies)
    {
        if (arguments.Count != 2) throw new JinjaValueException("source requires exactly two arguments.");
        var key = Text(arguments[0]) + "." + Text(arguments[1]);
        if (!context.Sources.TryGetValue(key, out var relation)) throw new JinjaValueException($"Unknown source: {key}.");
        dependencies.Add(key);
        return JinjaValue.From(context.RenderRelation(relation));
    }

    private static JinjaValue ResolveVariable(IReadOnlyList<JinjaValue> arguments, DbtJinjaContext context)
    {
        if (arguments.Count is < 1 or > 2) throw new JinjaValueException("var requires a name and optional default.");
        var name = Text(arguments[0]);
        if (context.Variables.TryGetValue(name, out var value)) return JinjaValue.From(value);
        return arguments.Count == 2 ? arguments[1] : JinjaValue.Undefined;
    }

    private static JinjaValue ResolveEnvironmentVariable(IReadOnlyList<JinjaValue> arguments, DbtJinjaContext context)
    {
        if (arguments.Count is < 1 or > 2) throw new JinjaValueException("env_var requires a name and optional default.");
        var name = Text(arguments[0]);
        if (!context.AllowedEnvironmentVariables.Contains(name)) throw new JinjaValueException($"Environment variable is not allowed: {name}.");
        var value = context.Environment(name);
        return value is not null ? JinjaValue.From(value) : arguments.Count == 2 ? arguments[1] : JinjaValue.Undefined;
    }

    private static JinjaValue WriteLog(IReadOnlyList<JinjaValue> arguments, DbtJinjaContext context)
    {
        if (arguments.Count is < 1 or > 2) throw new JinjaValueException("log requires a message and optional info flag.");
        var info = arguments.Count == 1 || Boolean(arguments[1]);
        context.Log(JinjaValue.ToDisplayString(arguments[0]), info);
        return JinjaValue.Undefined;
    }

    private static JinjaValue Return(IReadOnlyList<JinjaValue> arguments)
    {
        if (arguments.Count != 1) throw new JinjaValueException("return requires exactly one value.");
        throw new JinjaReturnException(arguments[0]);
    }

    private static JinjaValue IsIncremental(IReadOnlyList<JinjaValue> arguments, DbtJinjaContext context)
    {
        if (arguments.Count != 0) throw new JinjaValueException("is_incremental requires no arguments.");
        // Offline compilation targets the existing SQL Server compiler path, where the false literal is 0.
        // Runtime keeps a real boolean for Jinja control flow and adapter-specific rendering.
        if (context.Phase != DbtJinjaPhase.Execute) return JinjaValue.From(0L);
        return JinjaValue.From(context.CurrentMaterialization == Materialization.Incremental && context.CurrentRelationExists && !context.FullRefresh);
    }

    private static JinjaValue RunQuery(IReadOnlyList<JinjaValue> arguments, DbtJinjaContext context, CancellationToken cancellationToken)
    {
        if (arguments.Count != 1 || arguments[0].Kind != JinjaValueKind.Text) throw new JinjaValueException("run_query requires exactly one SQL text argument.");
        if (context.DiscoverConfiguration || context.AllowRuntimePlanning) return JinjaValue.None;
        if (context.Phase != DbtJinjaPhase.Execute) throw new JinjaValueException("run_query is only available during execution.");
        if (context.RunQuery is null) throw new JinjaValueException("No query executor is configured for this execution.");
        return context.RunQuery(arguments[0].Text, cancellationToken).GetAwaiter().GetResult();
    }

    private sealed class ExceptionCallable(bool warning, DbtJinjaContext context) : IJinjaCallable
    {
        public JinjaValue Invoke(IReadOnlyList<JinjaValue> arguments, IReadOnlyList<string?> names)
        {
            if (names.Any(static name => name is not null) || arguments.Count != 1) throw new JinjaValueException("exceptions functions require exactly one message.");
            var message = JinjaValue.ToDisplayString(arguments[0]);
            if (!warning) throw new JinjaValueException(message, "DBT4001");
            context.Log(message, false);
            return JinjaValue.Undefined;
        }
    }

    private static JinjaValue CaptureConfiguration(IReadOnlyList<JinjaValue> arguments, IReadOnlyList<string?> names, List<DbtJinjaConfigLayer> target)
    {
        if (arguments.Count != names.Count || names.Any(static name => name is null)) throw new JinjaValueException("config accepts named arguments only.");
        var values = names.Cast<string>().Zip(arguments).ToDictionary(pair => pair.First, pair => pair.Second, StringComparer.Ordinal);
        if (values.Count != names.Count) throw new JinjaValueException("config contains duplicate arguments.");
        var supported = new HashSet<string>(StringComparer.Ordinal) { "materialized", "database", "schema", "alias", "unique_key", "incremental_strategy", "tags", "enabled", "pre_hook", "post_hook", "on_schema_change" };
        if (values.Keys.Any(key => !supported.Contains(key))) throw new JinjaValueException("Unsupported config argument.");
        target.Add(new DbtJinjaConfigLayer(
            Materialization: values.TryGetValue("materialized", out var materialized) ? ParseMaterialization(Text(materialized)) : null,
            Database: values.TryGetValue("database", out var database) ? Text(database) : null,
            Schema: values.TryGetValue("schema", out var schema) ? Text(schema) : null,
            Alias: values.TryGetValue("alias", out var alias) ? Text(alias) : null,
            UniqueKey: values.TryGetValue("unique_key", out var key) ? Strings(key) : default,
            IncrementalStrategy: values.TryGetValue("incremental_strategy", out var strategy) ? ParseStrategy(Text(strategy)) : null,
            Tags: values.TryGetValue("tags", out var tags) ? Strings(tags).ToImmutableHashSet(StringComparer.Ordinal) : null,
            Enabled: values.TryGetValue("enabled", out var enabled) ? Boolean(enabled) : null,
            PreHooks: values.TryGetValue("pre_hook", out var preHook) ? Strings(preHook) : default,
            PostHooks: values.TryGetValue("post_hook", out var postHook) ? Strings(postHook) : default,
            OnSchemaChange: values.TryGetValue("on_schema_change", out var onSchemaChange) ? Text(onSchemaChange) : null));
        // dbt's expression form is `{{ config(...) }}`. It records metadata but
        // emits no SQL token; returning Undefined prevents the sentinel value
        // from reaching the SQL source validator.
        return JinjaValue.Undefined;
    }

    private static Materialization ParseMaterialization(string value) => value switch { "view" => Materialization.View, "table" => Materialization.Table, "ephemeral" => Materialization.Ephemeral, "incremental" => Materialization.Incremental, _ => throw new JinjaValueException("Unsupported materialized configuration.") };
    private static IncrementalStrategy ParseStrategy(string value) => value switch { "append" => IncrementalStrategy.Append, "upsert" => IncrementalStrategy.Upsert, "delete_insert" or "delete+insert" => IncrementalStrategy.DeleteInsert, _ => throw new JinjaValueException("Unsupported incremental_strategy configuration.") };
    private static bool Boolean(JinjaValue value) => value.Kind == JinjaValueKind.Boolean ? value.Boolean : throw new JinjaValueException("Expected boolean argument.");
    private static ImmutableArray<string> Strings(JinjaValue value) => value.Kind switch { JinjaValueKind.Text => [value.Text], JinjaValueKind.List => value.List.Select(Text).ToImmutableArray(), _ => throw new JinjaValueException("Expected text or list of text.") };

    private static string OneText(string function, IReadOnlyList<JinjaValue> arguments)
    {
        if (arguments.Count != 1) throw new JinjaValueException($"{function} requires exactly one argument.");
        return Text(arguments[0]);
    }
    private static string Text(JinjaValue value) => value.Kind == JinjaValueKind.Text ? value.Text : throw new JinjaValueException("Expected text argument.");
    private static bool IsTemplateIdentifier(string value) => value.Length > 0 && (char.IsLetter(value[0]) || value[0] == '_') && value.All(character => char.IsLetterOrDigit(character) || character == '_');
}
