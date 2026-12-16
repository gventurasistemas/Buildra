using System.Security.Cryptography;
using System.Text;
using System.Runtime.CompilerServices;

namespace DataBuildra.Core;

public sealed record SeedDocument(string Name, IReadOnlyList<string> Headers, IReadOnlyList<IReadOnlyList<string>> Rows, string Sha256);

public static class SeedCsv
{
    public static async Task<IReadOnlyList<string>> ReadHeadersAsync(string workspaceRoot, string path, CancellationToken cancellationToken = default)
    {
        var root = Path.GetFullPath(workspaceRoot); var full = Path.GetFullPath(path);
        if (!full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !File.Exists(full)) throw new BuildException("Seed must be a file inside the workspace.");
        await using var input = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
        using var reader = new StreamReader(input, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 64 * 1024);
        var header = await reader.ReadLineAsync(cancellationToken) ?? throw new BuildException("Seed CSV requires a header.");
        var headers = Parse(header);
        if (headers.Count == 0 || headers.Distinct(StringComparer.OrdinalIgnoreCase).Count() != headers.Count || headers.Any(string.IsNullOrWhiteSpace)) throw new BuildException("Seed CSV headers must be unique and nonempty.");
        return headers;
    }

    public static async IAsyncEnumerable<IReadOnlyList<string>> ReadRowsAsync(
        string workspaceRoot,
        string path,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var root = Path.GetFullPath(workspaceRoot);
        var full = Path.GetFullPath(path);
        if (!full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !File.Exists(full)) throw new BuildException("Seed must be a file inside the workspace.");
        await using var input = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
        using var reader = new StreamReader(input, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 64 * 1024);
        var header = await reader.ReadLineAsync(cancellationToken);
        if (header is null) throw new BuildException("Seed CSV requires a header.");
        var headers = Parse(header);
        if (headers.Count == 0 || headers.Distinct(StringComparer.OrdinalIgnoreCase).Count() != headers.Count || headers.Any(string.IsNullOrWhiteSpace)) throw new BuildException("Seed CSV headers must be unique and nonempty.");
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (line.Length == 0) continue;
            var row = Parse(line);
            if (row.Count != headers.Count) throw new BuildException("Seed CSV row has an invalid column count.");
            yield return row;
        }
    }

    public static async Task<SeedDocument> ReadAsync(string workspaceRoot, string path, CancellationToken cancellationToken)
    {
        var root = Path.GetFullPath(workspaceRoot);
        var full = Path.GetFullPath(path);
        if (!full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !File.Exists(full)) throw new BuildException("Seed must be a file inside the workspace.");
        await using var input = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
        using var reader = new StreamReader(input, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 64 * 1024, leaveOpen: true);
        var header = await reader.ReadLineAsync(cancellationToken);
        if (header is null) throw new BuildException("Seed CSV requires a header.");
        var headers = Parse(header);
        if (headers.Count == 0 || headers.Distinct(StringComparer.OrdinalIgnoreCase).Count() != headers.Count || headers.Any(string.IsNullOrWhiteSpace)) throw new BuildException("Seed CSV headers must be unique and nonempty.");
        var rows = new List<IReadOnlyList<string>>();
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            if (line.Length == 0) continue;
            var row = Parse(line);
            if (row.Count != headers.Count) throw new BuildException("Seed CSV row has an invalid column count.");
            rows.Add(row);
        }
        input.Position = 0;
        var hash = await SHA256.HashDataAsync(input, cancellationToken);
        return new SeedDocument(Identifier.Require(Path.GetFileNameWithoutExtension(full)), headers, rows, Convert.ToHexString(hash).ToLowerInvariant());
    }
    private static List<string> Parse(string line)
    {
        var values = new List<string>(); var value = new StringBuilder(); var quoted = false;
        for (var i=0;i<line.Length;i++) { var c=line[i]; if (c=='"' && quoted && i+1<line.Length && line[i+1]=='"') { value.Append(c); i++; } else if (c=='"') quoted=!quoted; else if (c==',' && !quoted) { values.Add(value.ToString()); value.Clear(); } else value.Append(c); }
        if (quoted) throw new BuildException("Seed CSV has an unclosed quote."); values.Add(value.ToString()); return values;
    }
}
