using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using DataBuildra.Jinja;

namespace DataBuildra.Jinja.Dbt;

/// <summary>Allowlisted macro template registry for project and package namespaces.</summary>
public sealed record DbtMacroTemplate(string Package, string Name, string Content, string? Adapter = null)
{
    public string Package { get; } = RequireSegment(Package, nameof(Package));
    public string Name { get; } = RequireSegment(Name, nameof(Name));
    public string Content { get; } = string.IsNullOrWhiteSpace(Content) ? throw new ArgumentException("Macro content is required.", nameof(Content)) : Content;
    public string? Adapter { get; } = Adapter is null ? null : RequireSegment(Adapter, nameof(Adapter));

    internal string TemplateName => Adapter is null ? $"{Package}/{Name}.sql" : $"{Package}/{Name}.{Adapter}.sql";
    private static string RequireSegment(string value, string parameter) => string.IsNullOrWhiteSpace(value) || value.IndexOfAny(['/', '\\', ':']) >= 0 ? throw new ArgumentException("Macro namespace segments must be relative names.", parameter) : value;
}

public sealed class DbtMacroRegistry
{
    public static DbtMacroRegistry Empty { get; } = new([]);
    private readonly ImmutableDictionary<(string Package, string Name, string? Adapter), DbtMacroTemplate> templates;
    public IEnumerable<DbtMacroTemplate> Templates => templates.Values;
    public string Fingerprint => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", templates.Values.OrderBy(t => t.Package).ThenBy(t => t.Name).ThenBy(t => t.Adapter).Select(t => $"{t.Package}|{t.Name}|{t.Adapter}|{t.Content}")))));

    public DbtMacroRegistry(IEnumerable<DbtMacroTemplate> templates)
    {
        ArgumentNullException.ThrowIfNull(templates);
        var result = ImmutableDictionary.CreateBuilder<(string, string, string?), DbtMacroTemplate>(new KeyComparer());
        foreach (var template in templates)
            if (!result.TryAdd((template.Package, template.Name, template.Adapter), template))
                throw new ArgumentException($"Duplicate macro '{template.Package}.{template.Name}'.", nameof(templates));
        this.templates = result.ToImmutable();
    }

    public bool TryResolve(string package, string name, string adapter, out DbtMacroTemplate template) =>
        templates.TryGetValue((package, name, adapter), out template!) || templates.TryGetValue((package, name, null), out template!);

    public JinjaInMemoryTemplateLoader CreateLoader() => new(templates.Values.Select(template => new JinjaTemplateSource(template.TemplateName, template.Content)));

    public IJinjaCallable CreateDispatcher(DbtJinjaContext context, JinjaExecutionLimits? limits, CancellationToken cancellationToken) => new Dispatcher(this, context, limits, cancellationToken);

    public IJinjaCallable CreateCallable(DbtMacroTemplate template, DbtJinjaContext context, JinjaExecutionLimits? limits, CancellationToken cancellationToken) => new MacroCall(this, template, context, limits, cancellationToken);

    private sealed class Dispatcher(DbtMacroRegistry registry, DbtJinjaContext context, JinjaExecutionLimits? limits, CancellationToken cancellationToken) : IJinjaCallable
    {
        public JinjaValue Invoke(IReadOnlyList<JinjaValue> arguments, IReadOnlyList<string?> names)
        {
            if (names.Any(static name => name is not null) || arguments.Count is < 1 or > 2 || arguments.Any(argument => argument.Kind != JinjaValueKind.Text)) throw new JinjaValueException("adapter.dispatch requires a macro name and optional package name.");
            var name = arguments[0].Text;
            var package = arguments.Count == 2 ? arguments[1].Text : "project";
            if (!registry.TryResolve(package, name, context.Target.Adapter, out var template)) throw new JinjaValueException($"Dispatched macro '{package}.{name}' was not found.");
            return JinjaValue.FromCallable(new MacroCall(registry, template, context, limits, cancellationToken));
        }
    }

    private sealed class MacroCall(DbtMacroRegistry registry, DbtMacroTemplate template, DbtJinjaContext context, JinjaExecutionLimits? limits, CancellationToken cancellationToken) : IJinjaCallable
    {
        public JinjaValue Invoke(IReadOnlyList<JinjaValue> arguments, IReadOnlyList<string?> names)
        {
            if (names.Any(static name => name is not null)) throw new JinjaValueException("Dispatched macros do not accept named arguments yet.");
            var variables = context.Variables.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
            for (var index = 0; index < arguments.Count; index++) variables[$"__dispatch_{index}"] = JinjaValue.ToDisplayString(arguments[index]);
            var invocation = string.Join(", ", arguments.Select((_, index) => $"var('__dispatch_{index}')"));
            var source = template.Content + $"{{{{ {template.Name}({invocation}) }}}}";
            var nestedContext = new DbtJinjaContext(context.Phase, context.CurrentRelation, context.Target, context.Models, context.Sources, variables, context.AllowedEnvironmentVariables, context.Environment, context.RenderRelation, context.ConfigurationLayers, registry, context.Log);
            var nested = DbtJinjaRenderer.RenderAsync(source, template.TemplateName, nestedContext, limits, registry.CreateLoader(), cancellationToken).GetAwaiter().GetResult();
            if (!nested.Render.Success) throw new JinjaValueException(nested.Render.Diagnostics.First(diagnostic => diagnostic.Severity == JinjaDiagnosticSeverity.Error).Message);
            return JinjaValue.From(nested.Render.Output);
        }
    }

    private sealed class KeyComparer : IEqualityComparer<(string Package, string Name, string? Adapter)>
    {
        public bool Equals((string Package, string Name, string? Adapter) x, (string Package, string Name, string? Adapter) y) =>
            string.Equals(x.Package, y.Package, StringComparison.OrdinalIgnoreCase) && string.Equals(x.Name, y.Name, StringComparison.OrdinalIgnoreCase) && string.Equals(x.Adapter, y.Adapter, StringComparison.OrdinalIgnoreCase);
        public int GetHashCode((string Package, string Name, string? Adapter) key) => HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(key.Package), StringComparer.OrdinalIgnoreCase.GetHashCode(key.Name), key.Adapter is null ? 0 : StringComparer.OrdinalIgnoreCase.GetHashCode(key.Adapter));
    }
}
