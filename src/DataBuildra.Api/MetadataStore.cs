using System.Collections.Concurrent;
using Dapper;
using Npgsql;

namespace DataBuildra.Api;

public sealed record CreateProjectRequest(string? Name, string? ProjectRoot = null);
public sealed record ProjectResponse(Guid Id, string Name, DateTimeOffset CreatedAtUtc, string? ProjectRoot = null);
public sealed record CreateRunRequest(Guid ProjectId, string? IdempotencyKey);
public sealed record RunResponse(Guid Id, Guid ProjectId, string Status, DateTimeOffset CreatedAtUtc);
public sealed record CreateConnectionRequest(string? Name, string? Adapter, string? SecretReference);
public sealed record ConnectionResponse(Guid Id, Guid ProjectId, string Name, string Adapter, string SecretReference, DateTimeOffset CreatedAtUtc);
public sealed record CreateScheduleRequest(string? CronExpression);
public sealed record ScheduleResponse(Guid Id, Guid ProjectId, string CronExpression, bool Enabled, DateTimeOffset CreatedAtUtc);

public interface IMetadataStore
{
    Task<bool> CheckHealthAsync(CancellationToken cancellationToken) => Task.FromResult(true);
    Task<IReadOnlyList<ProjectResponse>> ListProjectsAsync(CancellationToken cancellationToken);
    Task<ProjectResponse> CreateProjectAsync(string name, CancellationToken cancellationToken, string? projectRoot = null);
    Task<RunResponse?> CreateRunAsync(Guid projectId, string idempotencyKey, CancellationToken cancellationToken);
    Task<RunResponse?> GetRunAsync(Guid runId, CancellationToken cancellationToken);
    Task<IReadOnlyList<RunResponse>> ListRunsAsync(Guid projectId, CancellationToken cancellationToken);
    Task<RunResponse?> CancelRunAsync(Guid runId, CancellationToken cancellationToken);
    Task<RunResponse?> SetRunStatusAsync(Guid runId, string status, CancellationToken cancellationToken);
    Task<IReadOnlyList<ConnectionResponse>> ListConnectionsAsync(Guid? projectId, CancellationToken cancellationToken);
    Task<ConnectionResponse?> CreateConnectionAsync(Guid projectId, string name, string adapter, string secretReference, CancellationToken cancellationToken);
    Task<IReadOnlyList<ScheduleResponse>> ListSchedulesAsync(Guid projectId, CancellationToken cancellationToken);
    Task<ScheduleResponse?> CreateScheduleAsync(Guid projectId, string cronExpression, CancellationToken cancellationToken);
}

public sealed class InMemoryMetadataStore : IMetadataStore
{
    private readonly ConcurrentDictionary<Guid, ProjectResponse> _projects = new();
    private readonly ConcurrentDictionary<Guid, RunResponse> _runs = new();
    private readonly ConcurrentDictionary<(Guid ProjectId, string Key), Guid> _runsByIdempotencyKey = new();
    private readonly ConcurrentDictionary<Guid, ConnectionResponse> _connections = new();
    private readonly ConcurrentDictionary<Guid, ScheduleResponse> _schedules = new();

    public Task<IReadOnlyList<ProjectResponse>> ListProjectsAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<ProjectResponse>>(_projects.Values.OrderBy(project => project.CreatedAtUtc).ToArray());
    }

    public Task<ProjectResponse> CreateProjectAsync(string name, CancellationToken cancellationToken, string? projectRoot = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var project = new ProjectResponse(Guid.NewGuid(), name, DateTimeOffset.UtcNow, projectRoot);
        if (!_projects.TryAdd(project.Id, project))
        {
            throw new InvalidOperationException("Não foi possível criar o projeto.");
        }

        return Task.FromResult(project);
    }

    public Task<RunResponse?> CreateRunAsync(Guid projectId, string idempotencyKey, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_projects.ContainsKey(projectId))
        {
            return Task.FromResult<RunResponse?>(null);
        }

        var runId = _runsByIdempotencyKey.GetOrAdd((projectId, idempotencyKey), _ => Guid.NewGuid());
        var run = _runs.GetOrAdd(runId, id => new RunResponse(id, projectId, "queued", DateTimeOffset.UtcNow));
        return Task.FromResult<RunResponse?>(run);
    }

    public Task<RunResponse?> GetRunAsync(Guid runId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_runs.TryGetValue(runId, out var run) ? run : null);
    }
    public Task<IReadOnlyList<RunResponse>> ListRunsAsync(Guid projectId, CancellationToken cancellationToken) { cancellationToken.ThrowIfCancellationRequested(); return Task.FromResult<IReadOnlyList<RunResponse>>(_runs.Values.Where(x => x.ProjectId == projectId).OrderByDescending(x => x.CreatedAtUtc).ToArray()); }
    public Task<RunResponse?> CancelRunAsync(Guid runId, CancellationToken cancellationToken) { cancellationToken.ThrowIfCancellationRequested(); if (!_runs.TryGetValue(runId, out var run) || run.Status is "succeeded" or "failed" or "cancelled") return Task.FromResult<RunResponse?>(null); var cancelled = run with { Status = "cancelled" }; _runs[runId] = cancelled; return Task.FromResult<RunResponse?>(cancelled); }
    public Task<RunResponse?> SetRunStatusAsync(Guid runId, string status, CancellationToken cancellationToken) { cancellationToken.ThrowIfCancellationRequested(); if (!_runs.TryGetValue(runId, out var run)) return Task.FromResult<RunResponse?>(null); var updated = run with { Status = status }; _runs[runId] = updated; return Task.FromResult<RunResponse?>(updated); }
    public Task<IReadOnlyList<ConnectionResponse>> ListConnectionsAsync(Guid? projectId, CancellationToken cancellationToken) { cancellationToken.ThrowIfCancellationRequested(); return Task.FromResult<IReadOnlyList<ConnectionResponse>>(_connections.Values.Where(x => projectId is null || x.ProjectId == projectId).OrderBy(x => x.Name).ToArray()); }
    public Task<ConnectionResponse?> CreateConnectionAsync(Guid projectId, string name, string adapter, string secretReference, CancellationToken cancellationToken) { cancellationToken.ThrowIfCancellationRequested(); if (!_projects.ContainsKey(projectId)) return Task.FromResult<ConnectionResponse?>(null); var connection = new ConnectionResponse(Guid.NewGuid(), projectId, name, adapter, secretReference, DateTimeOffset.UtcNow); _connections[connection.Id] = connection; return Task.FromResult<ConnectionResponse?>(connection); }
    public Task<IReadOnlyList<ScheduleResponse>> ListSchedulesAsync(Guid projectId, CancellationToken cancellationToken) { cancellationToken.ThrowIfCancellationRequested(); return Task.FromResult<IReadOnlyList<ScheduleResponse>>(_schedules.Values.Where(x => x.ProjectId == projectId).OrderBy(x => x.CreatedAtUtc).ToArray()); }
    public Task<ScheduleResponse?> CreateScheduleAsync(Guid projectId, string cronExpression, CancellationToken cancellationToken) { cancellationToken.ThrowIfCancellationRequested(); if (!_projects.ContainsKey(projectId)) return Task.FromResult<ScheduleResponse?>(null); var schedule = new ScheduleResponse(Guid.NewGuid(), projectId, cronExpression, true, DateTimeOffset.UtcNow); _schedules[schedule.Id] = schedule; return Task.FromResult<ScheduleResponse?>(schedule); }
}

public sealed class PostgresMetadataStore(string connectionString) : IMetadataStore
{
    public async Task<bool> CheckHealthAsync(CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT 1;", cancellationToken: cancellationToken));
        return true;
    }
    public async Task<IReadOnlyList<ProjectResponse>> ListProjectsAsync(CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        var projects = await connection.QueryAsync<ProjectRow>(new CommandDefinition(
            "SELECT id AS Id, name AS Name, created_at_utc AS CreatedAtUtc, project_root AS ProjectRoot FROM databuildra_projects ORDER BY created_at_utc;",
            cancellationToken: cancellationToken));
        return projects.Select(ToResponse).ToArray();
    }

    public async Task<ProjectResponse> CreateProjectAsync(string name, CancellationToken cancellationToken, string? projectRoot = null)
    {
        var project = new ProjectResponse(Guid.NewGuid(), name, DateTimeOffset.UtcNow, projectRoot);
        await using var connection = await OpenAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            "INSERT INTO databuildra_projects (id, name, project_root, created_at_utc) VALUES (@Id, @Name, @ProjectRoot, @CreatedAtUtc);",
            project,
            cancellationToken: cancellationToken));
        return project;
    }

    public async Task<RunResponse?> CreateRunAsync(Guid projectId, string idempotencyKey, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        var exists = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            "SELECT EXISTS (SELECT 1 FROM databuildra_projects WHERE id = @projectId);",
            new { projectId }, cancellationToken: cancellationToken));
        if (!exists)
        {
            return null;
        }

        var run = new RunResponse(Guid.NewGuid(), projectId, "queued", DateTimeOffset.UtcNow);
        await connection.ExecuteAsync(new CommandDefinition(
            "INSERT INTO databuildra_runs (id, project_id, idempotency_key, status, created_at_utc) VALUES (@Id, @ProjectId, @IdempotencyKey, @Status, @CreatedAtUtc) ON CONFLICT (project_id, idempotency_key) DO NOTHING;",
            new { run.Id, run.ProjectId, IdempotencyKey = idempotencyKey, run.Status, run.CreatedAtUtc }, cancellationToken: cancellationToken));
        var persisted = await connection.QuerySingleAsync<RunRow>(new CommandDefinition(
            "SELECT id AS Id, project_id AS ProjectId, status AS Status, created_at_utc AS CreatedAtUtc FROM databuildra_runs WHERE project_id = @projectId AND idempotency_key = @idempotencyKey;",
            new { projectId, idempotencyKey }, cancellationToken: cancellationToken));
        return ToResponse(persisted);
    }

    public async Task<RunResponse?> GetRunAsync(Guid runId, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        var run = await connection.QuerySingleOrDefaultAsync<RunRow>(new CommandDefinition(
            "SELECT id AS Id, project_id AS ProjectId, status AS Status, created_at_utc AS CreatedAtUtc FROM databuildra_runs WHERE id = @runId;",
            new { runId }, cancellationToken: cancellationToken));
        return run is null ? null : ToResponse(run);
    }
    public async Task<IReadOnlyList<RunResponse>> ListRunsAsync(Guid projectId, CancellationToken cancellationToken) { await using var connection = await OpenAsync(cancellationToken); var runs = await connection.QueryAsync<RunRow>(new CommandDefinition("SELECT id AS Id, project_id AS ProjectId, status AS Status, created_at_utc AS CreatedAtUtc FROM databuildra_runs WHERE project_id=@projectId ORDER BY created_at_utc DESC;", new { projectId }, cancellationToken: cancellationToken)); return runs.Select(ToResponse).ToArray(); }
    public async Task<RunResponse?> CancelRunAsync(Guid runId, CancellationToken cancellationToken) { await using var connection = await OpenAsync(cancellationToken); var run = await connection.QuerySingleOrDefaultAsync<RunRow>(new CommandDefinition("UPDATE databuildra_runs SET status='cancelled' WHERE id=@runId AND status NOT IN ('succeeded','failed','cancelled') RETURNING id AS Id, project_id AS ProjectId, status AS Status, created_at_utc AS CreatedAtUtc;", new { runId }, cancellationToken: cancellationToken)); return run is null ? null : ToResponse(run); }
    public async Task<RunResponse?> SetRunStatusAsync(Guid runId, string status, CancellationToken cancellationToken) { await using var connection = await OpenAsync(cancellationToken); var run = await connection.QuerySingleOrDefaultAsync<RunRow>(new CommandDefinition("UPDATE databuildra_runs SET status=@status WHERE id=@runId RETURNING id AS Id, project_id AS ProjectId, status AS Status, created_at_utc AS CreatedAtUtc;", new { runId, status }, cancellationToken: cancellationToken)); return run is null ? null : ToResponse(run); }
    public async Task<IReadOnlyList<ConnectionResponse>> ListConnectionsAsync(Guid? projectId, CancellationToken cancellationToken) { await using var connection = await OpenAsync(cancellationToken); var items = await connection.QueryAsync<ConnectionRow>(new CommandDefinition("SELECT id AS Id, project_id AS ProjectId, name AS Name, adapter AS Adapter, secret_reference AS SecretReference, created_at_utc AS CreatedAtUtc FROM databuildra_connections WHERE (@projectId IS NULL OR project_id = @projectId) ORDER BY name;", new { projectId }, cancellationToken: cancellationToken)); return items.Select(ToResponse).ToArray(); }
    public async Task<ConnectionResponse?> CreateConnectionAsync(Guid projectId, string name, string adapter, string secretReference, CancellationToken cancellationToken) { await using var connection = await OpenAsync(cancellationToken); var item = new ConnectionResponse(Guid.NewGuid(), projectId, name, adapter, secretReference, DateTimeOffset.UtcNow); var inserted = await connection.QuerySingleOrDefaultAsync<ConnectionRow>(new CommandDefinition("INSERT INTO databuildra_connections (id, project_id, name, adapter, secret_reference, created_at_utc) SELECT @Id, @ProjectId, @Name, @Adapter, @SecretReference, @CreatedAtUtc WHERE EXISTS (SELECT 1 FROM databuildra_projects WHERE id = @ProjectId) RETURNING id AS Id, project_id AS ProjectId, name AS Name, adapter AS Adapter, secret_reference AS SecretReference, created_at_utc AS CreatedAtUtc;", item, cancellationToken: cancellationToken)); return inserted is null ? null : ToResponse(inserted); }
    public async Task<IReadOnlyList<ScheduleResponse>> ListSchedulesAsync(Guid projectId, CancellationToken cancellationToken) { await using var connection = await OpenAsync(cancellationToken); var items = await connection.QueryAsync<ScheduleRow>(new CommandDefinition("SELECT id AS Id, project_id AS ProjectId, cron_expression AS CronExpression, enabled AS Enabled, created_at_utc AS CreatedAtUtc FROM databuildra_schedules WHERE project_id=@projectId ORDER BY created_at_utc;", new { projectId }, cancellationToken: cancellationToken)); return items.Select(ToResponse).ToArray(); }
    public async Task<ScheduleResponse?> CreateScheduleAsync(Guid projectId, string cronExpression, CancellationToken cancellationToken) { await using var connection = await OpenAsync(cancellationToken); var item = new ScheduleResponse(Guid.NewGuid(), projectId, cronExpression, true, DateTimeOffset.UtcNow); var inserted = await connection.QuerySingleOrDefaultAsync<ScheduleRow>(new CommandDefinition("INSERT INTO databuildra_schedules (id, project_id, cron_expression, enabled, created_at_utc) SELECT @Id, @ProjectId, @CronExpression, @Enabled, @CreatedAtUtc WHERE EXISTS (SELECT 1 FROM databuildra_projects WHERE id = @ProjectId) RETURNING id AS Id, project_id AS ProjectId, cron_expression AS CronExpression, enabled AS Enabled, created_at_utc AS CreatedAtUtc;", item, cancellationToken: cancellationToken)); return inserted is null ? null : ToResponse(inserted); }

    private static ProjectResponse ToResponse(ProjectRow row) => new(row.Id, row.Name, ToUtc(row.CreatedAtUtc), row.ProjectRoot);
    private static RunResponse ToResponse(RunRow row) => new(row.Id, row.ProjectId, row.Status, ToUtc(row.CreatedAtUtc));
    private static ConnectionResponse ToResponse(ConnectionRow row) => new(row.Id, row.ProjectId, row.Name, row.Adapter, row.SecretReference, ToUtc(row.CreatedAtUtc));
    private static ScheduleResponse ToResponse(ScheduleRow row) => new(row.Id, row.ProjectId, row.CronExpression, row.Enabled, ToUtc(row.CreatedAtUtc));
    private static DateTimeOffset ToUtc(DateTime value) => new(value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc));

    private sealed record ProjectRow(Guid Id, string Name, DateTime CreatedAtUtc, string? ProjectRoot);
    private sealed record RunRow(Guid Id, Guid ProjectId, string Status, DateTime CreatedAtUtc);
    private sealed record ConnectionRow(Guid Id, Guid ProjectId, string Name, string Adapter, string SecretReference, DateTime CreatedAtUtc);
    private sealed record ScheduleRow(Guid Id, Guid ProjectId, string CronExpression, bool Enabled, DateTime CreatedAtUtc);

    private async Task<NpgsqlConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }
}
