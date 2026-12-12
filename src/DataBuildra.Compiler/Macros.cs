using System.Collections.Immutable;
using DataBuildra.Core;

namespace DataBuildra.Compiler;

public sealed record MacroDefinition
{
    public MacroDefinition(string name, ImmutableArray<string> parameters, string template, string? adapter = null)
    {
        Name = Identifier.Require(name);
        Parameters = parameters.Select(Identifier.Require).ToImmutableArray();
        if (Parameters.Distinct(StringComparer.OrdinalIgnoreCase).Count() != Parameters.Length)
            throw new ArgumentException("Macro parameters must be unique.", nameof(parameters));
        Template = string.IsNullOrWhiteSpace(template) ? throw new ArgumentException("A macro template is required.", nameof(template)) : template;
        Adapter = string.IsNullOrWhiteSpace(adapter) ? null : Identifier.Require(adapter);
    }

    public string Name { get; }
    public ImmutableArray<string> Parameters { get; }
    public string Template { get; }
    public string? Adapter { get; }
}

public sealed class MacroRegistry
{
    private readonly Dictionary<(string Name, string? Adapter), MacroDefinition> macros = new(new MacroKeyComparer());

    public MacroRegistry(IEnumerable<MacroDefinition> definitions)
    {
        foreach (var definition in definitions)
        {
            var key = (definition.Name, definition.Adapter);
            if (!macros.TryAdd(key, definition)) throw new BuildException($"Duplicate macro: {definition.Name}.");
        }
    }

    public bool TryResolve(string name, string adapter, out MacroDefinition definition) =>
        macros.TryGetValue((name, adapter), out definition!) || macros.TryGetValue((name, null), out definition!);

    private sealed class MacroKeyComparer : IEqualityComparer<(string Name, string? Adapter)>
    {
        public bool Equals((string Name, string? Adapter) x, (string Name, string? Adapter) y) =>
            string.Equals(x.Name, y.Name, StringComparison.OrdinalIgnoreCase) && string.Equals(x.Adapter, y.Adapter, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode((string Name, string? Adapter) value) =>
            HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(value.Name), value.Adapter is null ? 0 : StringComparer.OrdinalIgnoreCase.GetHashCode(value.Adapter));
    }
}
