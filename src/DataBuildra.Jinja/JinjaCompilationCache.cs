using System.Collections.Concurrent;

namespace DataBuildra.Jinja;

public sealed class JinjaCompilationCache
{
    private readonly int capacity;
    private readonly ConcurrentDictionary<string, (JinjaTemplate Template, JinjaBytecode Bytecode)> entries = new(StringComparer.Ordinal);
    private long hits;
    private long misses;

    public JinjaCompilationCache(int capacity = 256) => this.capacity = capacity is < 1 or > 4096 ? throw new ArgumentOutOfRangeException(nameof(capacity)) : capacity;
    public int Count => entries.Count;
    public long Hits => Interlocked.Read(ref hits);
    public long Misses => Interlocked.Read(ref misses);

    public JinjaParseResult Parse(string templateName, string source, JinjaEnvironmentOptions? options = null)
    {
        var key = templateName + "\0" + source;
        if (entries.TryGetValue(key, out var cached)) { Interlocked.Increment(ref hits); return new(cached.Template, []); }
        Interlocked.Increment(ref misses);
        var parsed = JinjaParser.Parse(new JinjaTemplateSource(templateName, source), options);
        if (!parsed.Success) return parsed;
        var bytecode = JinjaBytecodeCompiler.Compile(parsed.Template);
        if (entries.Count >= capacity) entries.TryRemove(entries.Keys.First(), out _);
        entries[key] = (parsed.Template, bytecode);
        return parsed;
    }

    public bool TryGetBytecode(string templateName, string source, out JinjaBytecode bytecode)
    {
        if (entries.TryGetValue(templateName + "\0" + source, out var value)) { bytecode = value.Bytecode; return true; }
        bytecode = null!; return false;
    }
}
