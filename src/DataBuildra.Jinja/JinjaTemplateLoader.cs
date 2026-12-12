using System.Collections.Immutable;

namespace DataBuildra.Jinja;

/// <summary>In-memory, allowlisted template source for deterministic and isolated composition.</summary>
public sealed class JinjaInMemoryTemplateLoader : IJinjaTemplateLoader
{
    private readonly ImmutableDictionary<string, JinjaTemplateSource> templates;

    public JinjaInMemoryTemplateLoader(IEnumerable<JinjaTemplateSource> templates)
    {
        ArgumentNullException.ThrowIfNull(templates);
        var builder = ImmutableDictionary.CreateBuilder<string, JinjaTemplateSource>(StringComparer.Ordinal);
        foreach (var template in templates)
        {
            ArgumentNullException.ThrowIfNull(template);
            var name = Normalize(template.Name, null);
            if (!builder.TryAdd(name, new JinjaTemplateSource(name, template.Content)))
                throw new ArgumentException($"Duplicate template '{name}'.", nameof(templates));
        }
        this.templates = builder.ToImmutable();
    }

    public ValueTask<JinjaTemplateSource?> TryLoadAsync(string name, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var normalized = Normalize(name, null);
        return ValueTask.FromResult(templates.TryGetValue(normalized, out var template) ? template : null);
    }

    public ValueTask<JinjaTemplateSource?> TryLoadRelativeAsync(string name, string parentName, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var normalized = Normalize(name, parentName);
        return ValueTask.FromResult(templates.TryGetValue(normalized, out var template) ? template : null);
    }

    internal static string Normalize(string name, string? parentName)
    {
        if (string.IsNullOrWhiteSpace(name) || Path.IsPathRooted(name) || name.Contains('\\'))
            throw new JinjaValueException("Template name must be a relative slash-separated path.");
        var segments = new List<string>();
        if (parentName is not null)
        {
            var slash = parentName.LastIndexOf('/');
            if (slash >= 0) segments.AddRange(parentName[..slash].Split('/', StringSplitOptions.RemoveEmptyEntries));
        }
        foreach (var segment in name.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (segment == ".") continue;
            if (segment == "..")
            {
                if (segments.Count == 0) throw new JinjaValueException("Template path traversal is not allowed.");
                segments.RemoveAt(segments.Count - 1); continue;
            }
            if (segment.Contains(':', StringComparison.Ordinal)) throw new JinjaValueException("Template name must not contain a volume separator.");
            segments.Add(segment);
        }
        if (segments.Count == 0) throw new JinjaValueException("Template name must resolve to a file.");
        return string.Join('/', segments);
    }
}
