using System.Collections.Immutable;
using System.Globalization;

namespace DataBuildra.Jinja;

public enum JinjaValueKind
{
    Undefined,
    None,
    Boolean,
    Integral,
    FloatingPoint,
    Text,
    List,
    Map,
    HostObject,
    Callable
}

public interface IJinjaObject
{
    bool TryGetMember(string name, out JinjaValue value);
}
public interface IJinjaCallable
{
    JinjaValue Invoke(IReadOnlyList<JinjaValue> arguments, IReadOnlyList<string?> names);
}

public sealed class JinjaValueException : InvalidOperationException
{
    public JinjaValueException(string message, string code = "JINJA4004") : base(message) { Code = code; }
    public string Code { get; }
}

/// <summary>Internal control flow used by trusted host bindings to finish the active macro with a typed value.</summary>
public sealed class JinjaReturnException(JinjaValue value) : Exception
{
    public JinjaValue Value { get; } = value ?? throw new ArgumentNullException(nameof(value));
}

/// <summary>Immutable, sandboxed runtime value; arbitrary CLR objects are never implicitly exposed.</summary>
public sealed class JinjaValue
{
    public const int MaximumCollectionItems = 100_000;
    private readonly object? value;
    private JinjaValue(JinjaValueKind kind, object? value = null) { Kind = kind; this.value = value; }
    public static JinjaValue Undefined { get; } = new(JinjaValueKind.Undefined);
    public static JinjaValue None { get; } = new(JinjaValueKind.None);
    public JinjaValueKind Kind { get; }
    public bool Boolean => Require<bool>(JinjaValueKind.Boolean);
    public long Integral => Require<long>(JinjaValueKind.Integral);
    public double FloatingPoint => Require<double>(JinjaValueKind.FloatingPoint);
    public string Text => Require<string>(JinjaValueKind.Text);
    public ImmutableArray<JinjaValue> List => Require<ImmutableArray<JinjaValue>>(JinjaValueKind.List);
    public ImmutableDictionary<string, JinjaValue> Map => Require<ImmutableDictionary<string, JinjaValue>>(JinjaValueKind.Map);
    public IJinjaObject HostObject => Require<IJinjaObject>(JinjaValueKind.HostObject);
    public IJinjaCallable Callable => Require<IJinjaCallable>(JinjaValueKind.Callable);
    public bool Truthy => Kind switch
    {
        JinjaValueKind.Undefined or JinjaValueKind.None => false,
        JinjaValueKind.Boolean => Boolean,
        JinjaValueKind.Integral => Integral != 0,
        JinjaValueKind.FloatingPoint => FloatingPoint != 0 && !double.IsNaN(FloatingPoint),
        JinjaValueKind.Text => Text.Length != 0,
        JinjaValueKind.List => !List.IsEmpty,
        JinjaValueKind.Map => !Map.IsEmpty,
        _ => true
    };

    public static JinjaValue From(bool value) => new(JinjaValueKind.Boolean, value);
    public static JinjaValue From(long value) => new(JinjaValueKind.Integral, value);
    public static JinjaValue From(double value) => double.IsFinite(value) ? new(JinjaValueKind.FloatingPoint, value) : throw new JinjaValueException("Non-finite floating-point values are not supported.");
    public static JinjaValue From(string value) => new(JinjaValueKind.Text, value ?? throw new ArgumentNullException(nameof(value)));
    public static JinjaValue From(IEnumerable<JinjaValue> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var materialized = ImmutableArray.CreateBuilder<JinjaValue>();
        foreach (var value in values)
        {
            if (materialized.Count >= MaximumCollectionItems) throw new JinjaValueException($"Collection exceeds the maximum of {MaximumCollectionItems} items.");
            materialized.Add(value ?? throw new JinjaValueException("Collections cannot contain null values."));
        }
        return new(JinjaValueKind.List, materialized.ToImmutable());
    }
    public static JinjaValue From(IReadOnlyDictionary<string, JinjaValue> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count > MaximumCollectionItems) throw new JinjaValueException($"Collection exceeds the maximum of {MaximumCollectionItems} items.");
        return new(JinjaValueKind.Map, values.ToImmutableDictionary(StringComparer.Ordinal));
    }
    public static JinjaValue FromObject(IJinjaObject value) => new(JinjaValueKind.HostObject, value ?? throw new ArgumentNullException(nameof(value)));
    public static JinjaValue FromCallable(IJinjaCallable value) => new(JinjaValueKind.Callable, value ?? throw new ArgumentNullException(nameof(value)));
    public static JinjaValue FromObject(object value) => value is IJinjaObject safe ? FromObject(safe) : throw new JinjaValueException("Only explicitly authorized IJinjaObject values can enter the Jinja runtime.");

    public bool ValueEquals(JinjaValue other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (IsNumeric(this) && IsNumeric(other)) return ToDouble(this) == ToDouble(other);
        return Kind == other.Kind && Kind switch
        {
            JinjaValueKind.Undefined or JinjaValueKind.None => true,
            JinjaValueKind.Boolean => Boolean == other.Boolean,
            JinjaValueKind.Text => Text.Equals(other.Text, StringComparison.Ordinal),
            JinjaValueKind.List => List.SequenceEqual(other.List, JinjaValueComparer.Instance),
            JinjaValueKind.Map => Map.Count == other.Map.Count && Map.All(pair => other.Map.TryGetValue(pair.Key, out var candidate) && pair.Value.ValueEquals(candidate)),
            _ => ReferenceEquals(value, other.value)
        };
    }

    public static int Compare(JinjaValue left, JinjaValue right)
    {
        if (IsNumeric(left) && IsNumeric(right)) return ToDouble(left).CompareTo(ToDouble(right));
        if (left.Kind == JinjaValueKind.Text && right.Kind == JinjaValueKind.Text) return StringComparer.Ordinal.Compare(left.Text, right.Text);
        throw new JinjaValueException($"Cannot compare {left.Kind} and {right.Kind}.");
    }

    public static JinjaValue Add(JinjaValue left, JinjaValue right)
    {
        if (left.Kind == JinjaValueKind.Text && right.Kind == JinjaValueKind.Text) return From(left.Text + right.Text);
        if (left.Kind == JinjaValueKind.List && right.Kind == JinjaValueKind.List) return From(left.List.Concat(right.List));
        if (!IsNumeric(left) || !IsNumeric(right)) throw new JinjaValueException($"Cannot add {left.Kind} and {right.Kind}.");
        return left.Kind == JinjaValueKind.Integral && right.Kind == JinjaValueKind.Integral ? From(checked(left.Integral + right.Integral)) : From(ToDouble(left) + ToDouble(right));
    }

    public static string ToDisplayString(JinjaValue value) => value.Kind switch
    {
        JinjaValueKind.Undefined => string.Empty,
        JinjaValueKind.None => "none",
        JinjaValueKind.Boolean => value.Boolean ? "True" : "False",
        JinjaValueKind.Integral => value.Integral.ToString(CultureInfo.InvariantCulture),
        JinjaValueKind.FloatingPoint => value.FloatingPoint.ToString("R", CultureInfo.InvariantCulture),
        JinjaValueKind.Text => value.Text,
        _ => value.Kind.ToString().ToLowerInvariant()
    };

    public IEnumerable<JinjaValue> Enumerate() => Kind switch
    {
        JinjaValueKind.List => List,
        JinjaValueKind.Map => Map.Values,
        JinjaValueKind.Text => Text.Select(character => From(character.ToString())),
        _ => throw new JinjaValueException($"{Kind} is not iterable.")
    };

    private T Require<T>(JinjaValueKind expected) => Kind == expected ? (T)value! : throw new JinjaValueException($"Value is {Kind}, not {expected}.");
    private static bool IsNumeric(JinjaValue value) => value.Kind is JinjaValueKind.Integral or JinjaValueKind.FloatingPoint;
    private static double ToDouble(JinjaValue value) => value.Kind == JinjaValueKind.Integral ? value.Integral : value.FloatingPoint;
    private sealed class JinjaValueComparer : IEqualityComparer<JinjaValue>
    {
        public static JinjaValueComparer Instance { get; } = new();
        public bool Equals(JinjaValue? x, JinjaValue? y) => ReferenceEquals(x, y) || (x is not null && y is not null && x.ValueEquals(y));
        public int GetHashCode(JinjaValue obj) => obj.Kind.GetHashCode();
    }
}
