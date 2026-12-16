using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using DataBuildra.Core;

namespace DataBuildra.Compiler;

public sealed class CompilationCache
{
    private readonly int capacity;
    private readonly ConcurrentDictionary<string, IReadOnlyList<CompiledModel>> entries = new(StringComparer.Ordinal);

    public CompilationCache(int capacity = 64) => this.capacity = capacity is < 1 or > 4096 ? throw new ArgumentOutOfRangeException(nameof(capacity)) : capacity;
    public int Count => entries.Count;

    public bool TryGet(Project project, string adapterName, out IReadOnlyList<CompiledModel> plan, string? dependencyFingerprint = null)
    {
        var key = Fingerprint(project, adapterName, dependencyFingerprint);
        return entries.TryGetValue(key, out plan!);
    }

    public IReadOnlyList<CompiledModel> GetOrAdd(Project project, string adapterName, Func<IReadOnlyList<CompiledModel>> factory, string? dependencyFingerprint = null)
    {
        ArgumentNullException.ThrowIfNull(project); ArgumentNullException.ThrowIfNull(factory);
        var key = Fingerprint(project, adapterName, dependencyFingerprint);
        if (entries.TryGetValue(key, out var existing)) return existing;
        var created = factory();
        if (entries.Count >= capacity) entries.TryRemove(entries.Keys.First(), out _);
        return entries.GetOrAdd(key, created);
    }

    private static string Fingerprint(Project project, string adapterName, string? dependencyFingerprint)
    {
        var text = new StringBuilder().Append(adapterName).Append('|').Append(dependencyFingerprint).Append('|').Append(project.Name).Append('|').Append(project.Profile);
        foreach (var model in project.Models.OrderBy(model => model.Name, StringComparer.OrdinalIgnoreCase)) text.Append('|').Append(model.Name).Append('|').Append(model.Path).Append('|').Append(model.Sql).Append('|').Append(model.Materialization);
        foreach (var source in project.Sources.OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase)) text.Append('|').Append(source.Key).Append('|').Append(source.Value.Sql);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }
}
