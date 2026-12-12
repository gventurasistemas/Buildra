using System.Security.Cryptography;
using System.Text;

namespace DataBuildra.Core;

public sealed record SeedDocument(string Name, IReadOnlyList<string> Headers, IReadOnlyList<IReadOnlyList<string>> Rows, string Sha256);

public static class SeedCsv
{
    public static async Task<SeedDocument> ReadAsync(string workspaceRoot, string path, CancellationToken cancellationToken)
    {
        var root = Path.GetFullPath(workspaceRoot);
        var full = Path.GetFullPath(path);
        if (!full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !File.Exists(full)) throw new BuildException("Seed must be a file inside the workspace.");
        var bytes = await File.ReadAllBytesAsync(full, cancellationToken);
        var lines = Encoding.UTF8.GetString(bytes).Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length < 1) throw new BuildException("Seed CSV requires a header.");
        var headers = Parse(lines[0]);
        if (headers.Count == 0 || headers.Distinct(StringComparer.OrdinalIgnoreCase).Count() != headers.Count || headers.Any(string.IsNullOrWhiteSpace)) throw new BuildException("Seed CSV headers must be unique and nonempty.");
        var rows = new List<IReadOnlyList<string>>();
        foreach (var line in lines.Skip(1)) { var row = Parse(line); if (row.Count != headers.Count) throw new BuildException("Seed CSV row has an invalid column count."); rows.Add(row); }
        return new SeedDocument(Identifier.Require(Path.GetFileNameWithoutExtension(full)), headers, rows, Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
    }
    private static List<string> Parse(string line)
    {
        var values = new List<string>(); var value = new StringBuilder(); var quoted = false;
        for (var i=0;i<line.Length;i++) { var c=line[i]; if (c=='"' && quoted && i+1<line.Length && line[i+1]=='"') { value.Append(c); i++; } else if (c=='"') quoted=!quoted; else if (c==',' && !quoted) { values.Add(value.ToString()); value.Clear(); } else value.Append(c); }
        if (quoted) throw new BuildException("Seed CSV has an unclosed quote."); values.Add(value.ToString()); return values;
    }
}
