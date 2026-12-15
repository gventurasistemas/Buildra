using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace DataBuildra.Core;

public enum SnapshotDeletePolicy { Ignore, Invalidate, Tombstone }
public enum SnapshotStrategy { Check, Timestamp }
public sealed record SnapshotDefinition(string Name, Relation Relation, string SourceSql, string UniqueKey, string ChangeColumn, SnapshotStrategy Strategy, SnapshotDeletePolicy DeletePolicy, IReadOnlyList<string>? BuildDependencies = null)
{
    public string Name { get; } = Identifier.Require(Name);
    public Relation Relation { get; } = Relation ?? throw new ArgumentNullException(nameof(Relation));
    public string SourceSql { get; } = string.IsNullOrWhiteSpace(SourceSql) ? throw new BuildException("Snapshot source_sql is required.") : SourceSql;
    public string UniqueKey { get; } = Identifier.Require(UniqueKey);
    public string ChangeColumn { get; } = Identifier.Require(ChangeColumn);
}
public sealed record SnapshotRow(
    string Key,
    string Checksum,
    DateTimeOffset ValidFromUtc,
    DateTimeOffset? ValidToUtc,
    bool IsDeleted = false,
    string? VersionKey = null);

public static class SnapshotEngine
{
    public static IReadOnlyList<SnapshotRow> ApplyTimestamp(IReadOnlyList<SnapshotRow> history, IReadOnlyDictionary<string,DateTimeOffset> source, DateTimeOffset nowUtc, SnapshotDeletePolicy deletionPolicy = SnapshotDeletePolicy.Ignore)
    {
        if (source.Any(pair => pair.Value.Offset != TimeSpan.Zero)) throw new BuildException("Snapshot source timestamps must be UTC.");
        var normalized = source.ToDictionary(pair => pair.Key, pair => pair.Value.UtcTicks.ToString(CultureInfo.InvariantCulture), StringComparer.Ordinal);
        foreach (var active in history.Where(row => row.ValidToUtc is null))
            if (normalized.TryGetValue(active.Key, out var incoming)
                && long.TryParse(active.Checksum, NumberStyles.Integer, CultureInfo.InvariantCulture, out var current)
                && long.Parse(incoming, CultureInfo.InvariantCulture) < current)
                normalized[active.Key] = active.Checksum;
        return Apply(history, normalized, nowUtc, deletionPolicy);
    }
    public static IReadOnlyList<SnapshotRow> Apply(IReadOnlyList<SnapshotRow> history, IReadOnlyDictionary<string,string> source, DateTimeOffset nowUtc, SnapshotDeletePolicy deletionPolicy = SnapshotDeletePolicy.Ignore)
    {
        if (nowUtc.Offset != TimeSpan.Zero) throw new BuildException("Snapshot clock must be UTC.");
        var result = history.ToList();
        var activeRows = result.Where(row => row.ValidToUtc is null).ToArray();
        if (activeRows.GroupBy(row => row.Key, StringComparer.Ordinal).Any(group => group.Count() != 1))
            throw new BuildException("Snapshot history contains more than one active version for a key.");

        var active = activeRows.ToDictionary(row => row.Key, StringComparer.Ordinal);
        foreach (var pair in source)
        {
            if (!active.TryGetValue(pair.Key, out var current))
            {
                result.Add(NewRow(pair.Key, pair.Value, nowUtc));
                continue;
            }

            if (current.Checksum == pair.Value && !current.IsDeleted) continue;
            result[result.IndexOf(current)] = current with { ValidToUtc = nowUtc };
            result.Add(NewRow(pair.Key, pair.Value, nowUtc));
        }

        if (deletionPolicy != SnapshotDeletePolicy.Ignore)
            foreach (var current in active.Values.Where(row => !source.ContainsKey(row.Key)).ToArray())
            {
                result[result.IndexOf(current)] = current with { ValidToUtc = nowUtc };
                if (deletionPolicy == SnapshotDeletePolicy.Tombstone)
                    result.Add(NewRow(current.Key, current.Checksum, nowUtc, true));
            }

        return result;
    }

    private static SnapshotRow NewRow(string key, string checksum, DateTimeOffset validFromUtc, bool isDeleted = false)
        => new(key, checksum, validFromUtc, null, isDeleted, CreateVersionKey(key, checksum, validFromUtc, isDeleted));

    private static string CreateVersionKey(string key, string checksum, DateTimeOffset validFromUtc, bool isDeleted)
    {
        var value = string.Concat(key, "\u001f", checksum, "\u001f", validFromUtc.UtcTicks.ToString(CultureInfo.InvariantCulture), "\u001f", isDeleted ? "1" : "0");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    }
}
