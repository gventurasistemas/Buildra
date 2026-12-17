using System.Collections.Immutable;
using System.Globalization;

namespace DataBuildra.Jinja;

public sealed class JinjaBuiltins
{
    private delegate JinjaValue JinjaCallable(IReadOnlyList<JinjaValue> arguments);
    private delegate JinjaValue JinjaNamedCallable(IReadOnlyList<JinjaValue> arguments, IReadOnlyList<string?> names);

    private readonly ImmutableDictionary<string, JinjaCallable> filters;
    private readonly ImmutableDictionary<string, JinjaCallable> functions;
    private readonly ImmutableDictionary<string, JinjaNamedCallable> namedFunctions;
    private readonly ImmutableDictionary<string, JinjaCallable> tests;

    private JinjaBuiltins(ImmutableDictionary<string, JinjaCallable> filters, ImmutableDictionary<string, JinjaCallable> functions, ImmutableDictionary<string, JinjaNamedCallable> namedFunctions, ImmutableDictionary<string, JinjaCallable> tests)
    { this.filters = filters; this.functions = functions; this.namedFunctions = namedFunctions; this.tests = tests; }

    public static JinjaBuiltins Create() => new(
        new Dictionary<string, JinjaCallable>(StringComparer.Ordinal)
        {
            ["lower"] = a => JinjaValue.From(Text(a, 1).ToLowerInvariant()), ["upper"] = a => JinjaValue.From(Text(a, 1).ToUpperInvariant()), ["trim"] = a => JinjaValue.From(Text(a, 1).Trim()),
            ["length"] = a => JinjaValue.From((long)Length(One(a))), ["default"] = a => !One(a).Truthy && a.Count > 1 ? a[1] : One(a),
            ["replace"] = a => JinjaValue.From(Text(a, 3).Replace(TextAt(a, 1), TextAt(a, 2), StringComparison.Ordinal)), ["join"] = a => JinjaValue.From(string.Join(TextAt(a, 1), One(a).Enumerate().Select(JinjaValue.ToDisplayString))),
            ["map"] = Map, ["select"] = a => JinjaValue.From(One(a).Enumerate().Where(value => value.Truthy)), ["reject"] = a => JinjaValue.From(One(a).Enumerate().Where(value => !value.Truthy)),
            ["int"] = a => JinjaValue.From(long.Parse(Text(a, 1), CultureInfo.InvariantCulture)), ["float"] = a => JinjaValue.From(double.Parse(Text(a, 1), CultureInfo.InvariantCulture)),
            ["list"] = a => JinjaValue.From(One(a).Enumerate()), ["sort"] = a => JinjaValue.From(One(a).Enumerate().OrderBy(JinjaValue.ToDisplayString, StringComparer.Ordinal))
        }.ToImmutableDictionary(StringComparer.Ordinal),
        new Dictionary<string, JinjaCallable>(StringComparer.Ordinal) { ["range"] = a => JinjaValue.From(Enumerable.Range(0, checked((int)One(a).Integral)).Select(value => JinjaValue.From((long)value))) }.ToImmutableDictionary(StringComparer.Ordinal),
        ImmutableDictionary<string, JinjaNamedCallable>.Empty,
        new Dictionary<string, JinjaCallable>(StringComparer.Ordinal) { ["defined"] = a => JinjaValue.From(One(a).Kind != JinjaValueKind.Undefined), ["none"] = a => JinjaValue.From(One(a).Kind == JinjaValueKind.None) }.ToImmutableDictionary(StringComparer.Ordinal));

    public JinjaBuiltins WithFilter(string name, Func<IReadOnlyList<JinjaValue>, JinjaValue> callable) => new(Add(filters, name, callable), functions, namedFunctions, tests);
    public JinjaBuiltins WithFunction(string name, Func<IReadOnlyList<JinjaValue>, JinjaValue> callable) => new(filters, Add(functions, name, callable, namedFunctions), namedFunctions, tests);
    public JinjaBuiltins WithNamedFunction(string name, Func<IReadOnlyList<JinjaValue>, IReadOnlyList<string?>, JinjaValue> callable) => new(filters, functions, AddNamed(namedFunctions, name, callable, functions), tests);
    public JinjaBuiltins WithTest(string name, Func<IReadOnlyList<JinjaValue>, JinjaValue> callable) => new(filters, functions, namedFunctions, Add(tests, name, callable));

    public JinjaValue InvokeFilter(string name, IReadOnlyList<JinjaValue> arguments) => Invoke(filters, name, arguments);
    public JinjaValue InvokeFunction(string name, IReadOnlyList<JinjaValue> arguments) => Invoke(functions, name, arguments);
    public JinjaValue InvokeFunction(string name, IReadOnlyList<JinjaValue> arguments, IReadOnlyList<string?> names)
    {
        ArgumentNullException.ThrowIfNull(names);
        if (namedFunctions.TryGetValue(name, out var callable)) return callable(arguments, names);
        if (names.Any(static name => name is not null)) throw new JinjaValueException($"Jinja callable '{name}' does not accept named arguments.");
        return InvokeFunction(name, arguments);
    }
    public JinjaValue InvokeTest(string name, IReadOnlyList<JinjaValue> arguments) => Invoke(tests, name, arguments);

    private static ImmutableDictionary<string, JinjaCallable> Add(ImmutableDictionary<string, JinjaCallable> registry, string name, Func<IReadOnlyList<JinjaValue>, JinjaValue> callable, ImmutableDictionary<string, JinjaNamedCallable>? named = null)
    { if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("A callable name is required.", nameof(name)); ArgumentNullException.ThrowIfNull(callable); if (registry.ContainsKey(name) || named?.ContainsKey(name) == true) throw new JinjaValueException($"Jinja callable '{name}' is already registered."); return registry.Add(name, arguments => callable(arguments)); }
    private static ImmutableDictionary<string, JinjaNamedCallable> AddNamed(ImmutableDictionary<string, JinjaNamedCallable> registry, string name, Func<IReadOnlyList<JinjaValue>, IReadOnlyList<string?>, JinjaValue> callable, ImmutableDictionary<string, JinjaCallable> functions)
    { if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("A callable name is required.", nameof(name)); ArgumentNullException.ThrowIfNull(callable); if (registry.ContainsKey(name) || functions.ContainsKey(name)) throw new JinjaValueException($"Jinja callable '{name}' is already registered."); return registry.Add(name, (arguments, names) => callable(arguments, names)); }
    private static JinjaValue Invoke(ImmutableDictionary<string, JinjaCallable> registry, string name, IReadOnlyList<JinjaValue> arguments)
    { ArgumentException.ThrowIfNullOrWhiteSpace(name); ArgumentNullException.ThrowIfNull(arguments); if (!registry.TryGetValue(name, out var callable)) throw new JinjaValueException($"Unsupported Jinja callable '{name}'."); return callable(arguments); }
    private static JinjaValue Map(IReadOnlyList<JinjaValue> arguments)
    { if (arguments.Count != 2) throw new JinjaValueException("Expected 2 arguments."); var member = TextAt(arguments, 1); return JinjaValue.From(One(arguments).Enumerate().Select(value => Member(value, member))); }
    private static JinjaValue Member(JinjaValue value, string member) => value.Kind switch { JinjaValueKind.Map when value.Map.TryGetValue(member, out var mapped) => mapped, JinjaValueKind.HostObject when value.HostObject.TryGetMember(member, out var hostMember) => hostMember, _ => JinjaValue.Undefined };
    private static JinjaValue One(IReadOnlyList<JinjaValue> args) { if (args.Count < 1) throw new JinjaValueException("At least one argument is required."); return args[0]; }
    private static string Text(IReadOnlyList<JinjaValue> args, int count) { if (args.Count != count) throw new JinjaValueException($"Expected {count} arguments."); return TextAt(args, 0); }
    private static string TextAt(IReadOnlyList<JinjaValue> args, int index) => args[index].Kind == JinjaValueKind.Text ? args[index].Text : throw new JinjaValueException("Expected text argument.");
    private static int Length(JinjaValue value) => value.Kind switch { JinjaValueKind.Text => value.Text.Length, JinjaValueKind.List => value.List.Length, JinjaValueKind.Map => value.Map.Count, _ => throw new JinjaValueException("Value has no length.") };
}
