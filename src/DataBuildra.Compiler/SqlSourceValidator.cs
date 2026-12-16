using DataBuildra.Core;

namespace DataBuildra.Compiler;

public sealed record SqlSourceAst(string Sql, bool HasCte);

public static class SqlSourceParser
{
    public static SqlSourceAst Parse(string sql, string modelName)
    {
        var value = sql.Trim();
        if (value.EndsWith(';')) value = value[..^1].TrimEnd();
        value = StripLeadingLineComments(value);
        if (Scan(value, modelName)) throw new BuildException($"Multiple statements are unsupported: {modelName}");
        var withoutComments = RemoveComments(value, modelName).TrimStart();
        if (!withoutComments.StartsWith("SELECT", StringComparison.OrdinalIgnoreCase) && !withoutComments.StartsWith("WITH", StringComparison.OrdinalIgnoreCase))
            throw new BuildException($"Only SELECT/CTE models are supported: {modelName}");
        return new SqlSourceAst(value, withoutComments.StartsWith("WITH", StringComparison.OrdinalIgnoreCase));
    }

    private static bool Scan(string sql, string modelName)
    {
        var quote = '\0';
        var lineComment = false;
        var blockComment = false;
        for (var i = 0; i < sql.Length; i++)
        {
            var c = sql[i];
            if (lineComment) { if (c is '\r' or '\n') lineComment = false; continue; }
            if (blockComment)
            {
                if (c == '*' && i + 1 < sql.Length && sql[i + 1] == '/') { blockComment = false; i++; }
                continue;
            }
            if (quote != '\0')
            {
                if (c == quote && i + 1 < sql.Length && sql[i + 1] == quote) { i++; continue; }
                if (c == quote) quote = '\0';
                continue;
            }
            if (c == '/' && i + 1 < sql.Length && sql[i + 1] == '*') { blockComment = true; i++; continue; }
            if (c == '-' && i + 1 < sql.Length && sql[i + 1] == '-') { lineComment = true; i++; continue; }
            if (c is '\'' or '"') { quote = c; continue; }
            if (c == ';') return true;
        }
        if (blockComment) throw new BuildException($"Unterminated SQL block comment: {modelName}");
        if (quote != '\0') throw new BuildException($"Unterminated SQL string or identifier: {modelName}");
        return false;
    }

    private static string StripLeadingLineComments(string sql)
    {
        var value = sql.TrimStart();
        while (value.StartsWith("--", StringComparison.Ordinal))
        {
            var lineEnd = value.IndexOf('\n');
            value = lineEnd < 0 ? string.Empty : value[(lineEnd + 1)..].TrimStart();
        }
        return value;
    }

    private static string RemoveComments(string sql, string modelName)
    {
        var output = new System.Text.StringBuilder(sql.Length);
        var line = false; var block = false; var quote = '\0';
        for (var i = 0; i < sql.Length; i++)
        {
            var c = sql[i];
            if (line) { if (c is '\r' or '\n') { line = false; output.Append(c); } continue; }
            if (block) { if (c == '*' && i + 1 < sql.Length && sql[i + 1] == '/') { block = false; i++; } continue; }
            if (quote != '\0') { output.Append(c); if (c == quote) { if (i + 1 < sql.Length && sql[i + 1] == quote) output.Append(sql[++i]); else quote = '\0'; } continue; }
            if (c == '-' && i + 1 < sql.Length && sql[i + 1] == '-') { line = true; i++; continue; }
            if (c == '/' && i + 1 < sql.Length && sql[i + 1] == '*') { block = true; i++; continue; }
            if (c is '\'' or '"') quote = c;
            output.Append(c);
        }
        return output.ToString();
    }
}
