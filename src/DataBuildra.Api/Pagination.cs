namespace DataBuildra.Api;

public sealed record PageResponse<T>(IReadOnlyList<T> Items, string? NextCursor);

public static class ApiPagination
{
    public static (int Limit, DateTimeOffset? Before, Guid? BeforeId) Parse(HttpRequest request)
    {
        var limit = Math.Clamp(int.TryParse(request.Query["limit"], out var value) ? value : 50, 1, 200);
        DateTimeOffset? before = null; Guid? beforeId = null;
        var cursor = request.Query["cursor"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(cursor))
        {
            try
            {
                var parts = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(cursor)).Split('|');
                if (parts.Length != 2 || !DateTimeOffset.TryParse(parts[0], null, System.Globalization.DateTimeStyles.RoundtripKind, out var timestamp) || !Guid.TryParse(parts[1], out var id)) throw new FormatException();
                before = timestamp; beforeId = id;
            }
            catch (FormatException) { throw new ArgumentException("cursor inválido."); }
        }
        return (limit, before, beforeId);
    }

    public static PageResponse<T> Slice<T>(IEnumerable<T> source, int limit, Func<T, DateTimeOffset> timestamp, Func<T, Guid> id, DateTimeOffset? before, Guid? beforeId)
    {
        var ordered = source.OrderByDescending(timestamp).ThenByDescending(id);
        if (before is not null && beforeId is not null) ordered = ordered.Where(item => timestamp(item) < before || (timestamp(item) == before && id(item) < beforeId)).OrderByDescending(timestamp).ThenByDescending(id);
        var page = ordered.Take(limit + 1).ToArray();
        var hasNext = page.Length > limit;
        var items = page.Take(limit).ToArray();
        var next = hasNext && items.Length > 0 ? Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes($"{timestamp(items[^1]):O}|{id(items[^1]):D}")) : null;
        return new(items, next);
    }
}
