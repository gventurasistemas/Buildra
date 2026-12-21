namespace DataBuildra.Api;

public sealed record ApiPrincipal(string Subject, bool IsAdministrator, IReadOnlySet<Guid> ProjectIds);
public sealed record AuditEntry(string Subject, string Action, Guid? ProjectId, DateTimeOffset RecordedAtUtc);
public interface IAuditStore { void Record(AuditEntry entry); IReadOnlyList<AuditEntry> Entries { get; } }
public sealed class InMemoryAuditStore : IAuditStore { private readonly List<AuditEntry> _entries = []; public IReadOnlyList<AuditEntry> Entries => _entries.AsReadOnly(); public void Record(AuditEntry entry) { lock (_entries) _entries.Add(entry); } }
public interface ISecretProvider { string? Resolve(string name); }
public sealed class EnvironmentSecretProvider : ISecretProvider { public string? Resolve(string name) { if (string.IsNullOrWhiteSpace(name) || !name.All(ch => char.IsLetterOrDigit(ch) || ch == '_')) throw new ArgumentException("Invalid secret name.", nameof(name)); return Environment.GetEnvironmentVariable(name); } }
public static class SecretReference
{
    public static bool IsValid(string value) => !string.IsNullOrWhiteSpace(value) && value.Length <= 128 && (char.IsLetter(value[0]) || value[0] == '_') && value.All(ch => char.IsLetterOrDigit(ch) || ch == '_');
}

public static class ApiSecurity
{
    public static IResult? Authorize(HttpRequest request, Guid? projectId, IAuditStore audit, out ApiPrincipal? principal)
    {
        principal = FromJwt(request.HttpContext.User);
        if (principal is null && request.HttpContext.RequestServices.GetRequiredService<IHostEnvironment>().IsDevelopment()) principal = FromDevelopmentHeaders(request);
        if (principal is null) return Results.Unauthorized();
        var subject = principal.Subject;
        if (projectId is not null && !principal.IsAdministrator && !principal.ProjectIds.Contains(projectId.Value)) { audit.Record(new(subject, "denied", projectId, DateTimeOffset.UtcNow)); return Results.StatusCode(StatusCodes.Status403Forbidden); }
        return null;
    }
    private static ApiPrincipal? FromDevelopmentHeaders(HttpRequest request)
    {
        var subject = request.Headers["X-DataBuildra-User"].FirstOrDefault(); if (string.IsNullOrWhiteSpace(subject)) return null;
        var admin = string.Equals(request.Headers["X-DataBuildra-Role"].FirstOrDefault(), "admin", StringComparison.Ordinal);
        return new(subject, admin, ParseProjects(request.Headers["X-DataBuildra-Projects"]));
    }
    private static ApiPrincipal? FromJwt(System.Security.Claims.ClaimsPrincipal user)
    {
        if (user.Identity?.IsAuthenticated != true) return null;
        var subject = user.FindFirst("sub")?.Value ?? user.Identity.Name;
        if (string.IsNullOrWhiteSpace(subject)) return null;
        var roles = user.Claims.Where(claim => claim.Type is "role" or System.Security.Claims.ClaimTypes.Role).Select(claim => claim.Value).Concat(KeycloakRoles(user));
        var admin = roles.Any(role => string.Equals(role, "admin", StringComparison.OrdinalIgnoreCase));
        return new(subject, admin, ParseProjects(user.Claims.Where(claim => claim.Type == "projects").Select(claim => claim.Value)));
    }
    private static HashSet<Guid> ParseProjects(IEnumerable<string> values) => values.SelectMany(value => value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).Select(value => Guid.TryParse(value, out var id) ? id : Guid.Empty).Where(id => id != Guid.Empty).ToHashSet();
    private static string[] KeycloakRoles(System.Security.Claims.ClaimsPrincipal user)
    {
        var realmAccess = user.FindFirst("realm_access")?.Value;
        if (string.IsNullOrWhiteSpace(realmAccess)) return [];
        try { using var document = System.Text.Json.JsonDocument.Parse(realmAccess); return document.RootElement.TryGetProperty("roles", out var roles) && roles.ValueKind == System.Text.Json.JsonValueKind.Array ? roles.EnumerateArray().Where(role => role.ValueKind == System.Text.Json.JsonValueKind.String).Select(role => role.GetString()!).ToArray() : []; }
        catch (System.Text.Json.JsonException) { return []; }
    }
}
