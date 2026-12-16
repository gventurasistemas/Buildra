using DataBuildra.Api;
using DataBuildra.Worker;
using System.Diagnostics;
using DataBuildra.Scheduler;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;

var builder = WebApplication.CreateBuilder(args);
var observabilityEnabled = builder.Configuration.GetValue("Observability:Enabled", false);
var maxConcurrentExecutions = builder.Configuration.GetValue("Execution:MaxConcurrent", 4);
builder.Services.AddSingleton(new ExecutionQuota(maxConcurrentExecutions));
builder.Services.AddOpenApi();
var oidcAuthority = builder.Configuration["Authentication:Oidc:Authority"];
var oidcAudience = builder.Configuration["Authentication:Oidc:Audience"];
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.MapInboundClaims = false;
    options.Authority = oidcAuthority;
    options.Audience = oidcAudience;
    options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
    options.TokenValidationParameters.ValidateIssuer = !string.IsNullOrWhiteSpace(oidcAuthority);
    options.TokenValidationParameters.ValidateAudience = !string.IsNullOrWhiteSpace(oidcAudience);
    options.TokenValidationParameters.ValidAudience = oidcAudience;
});
builder.Services.AddAuthorization();
builder.Services.AddSingleton<IAuditStore, InMemoryAuditStore>();
builder.Services.AddSingleton<ISecretProvider, EnvironmentSecretProvider>();

var connectionString = builder.Configuration["DATABUILDRA_API_CONNECTION_STRING"];
if (string.IsNullOrWhiteSpace(connectionString))
{
    builder.Services.AddSingleton<IMetadataStore, InMemoryMetadataStore>();
    builder.Services.AddSingleton<IProjectInsightsStore, InMemoryProjectInsightsStore>();
    builder.Services.AddSingleton<IRunQueue, InMemoryRunQueue>();
}
else
{
    builder.Services.AddSingleton<IMetadataStore>(_ => new PostgresMetadataStore(connectionString));
    builder.Services.AddSingleton<IProjectInsightsStore>(_ => new PostgresProjectInsightsStore(connectionString));
    builder.Services.AddSingleton<IRunQueue>(_ => new PostgresRunQueue(connectionString));
}
builder.Services.AddSingleton<IRunDispatcher, QueueRunDispatcher>();

var app = builder.Build();
app.UseAuthentication();
app.Use(async (context, next) =>
{
    if (context.Request.Headers.Authorization.Count > 0 && context.User.Identity?.IsAuthenticated != true)
    {
        var authentication = await context.AuthenticateAsync(JwtBearerDefaults.AuthenticationScheme);
        if (authentication.Succeeded && authentication.Principal is not null) context.User = authentication.Principal;
    }
    await next(context);
});
app.UseAuthorization();
app.MapOpenApi();

app.MapGet("/api/v1/health", () => Results.Ok(new { status = "ok" }));
app.MapGet("/health/live", () => Results.Ok(new { status = "live" }));
app.MapGet("/health/ready", async (IMetadataStore store, CancellationToken cancellationToken) =>
{
    try { return store is PostgresMetadataStore && !await store.CheckHealthAsync(cancellationToken) ? Results.StatusCode(503) : Results.Ok(new { status = "ready", metadata = store.GetType().Name }); }
    catch (Exception) { return Results.StatusCode(503); }
});
if (observabilityEnabled)
{
    app.Use(async (context, next) =>
    {
        using var activity = DataBuildraObservability.ActivitySource.StartActivity(context.Request.Path);
        var stopwatch = Stopwatch.StartNew();
        try { await next(context); }
        finally
        {
            DataBuildraObservability.Requests.Add(1, new KeyValuePair<string, object?>("method", context.Request.Method), new KeyValuePair<string, object?>("status", context.Response.StatusCode));
            activity?.SetTag("http.status_code", context.Response.StatusCode);
            activity?.SetTag("duration_ms", stopwatch.Elapsed.TotalMilliseconds);
        }
    });
}
app.MapGet("/api/v1/capabilities", () => Results.Ok(new
{
    projects = true,
    runs = true,
    runEvents = true,
    connections = true,
    graph = true,
    tests = true,
    freshness = true,
    schedules = true,
    cancellation = true,
}));
app.MapGet("/api/v1/connections", async (HttpRequest request, IAuditStore audit, IMetadataStore store, CancellationToken cancellationToken) =>
{
    if (ApiSecurity.Authorize(request, null, audit, out var principal) is { } denied) return denied;
    var connections = await store.ListConnectionsAsync(null, cancellationToken);
    return Results.Ok(principal!.IsAdministrator ? connections : connections.Where(x => principal.ProjectIds.Contains(x.ProjectId)));
});
app.MapPost("/api/v1/projects/{projectId:guid}/connections", async (HttpRequest request, IAuditStore audit, Guid projectId, CreateConnectionRequest body, IMetadataStore store, CancellationToken cancellationToken) =>
{
    if (ApiSecurity.Authorize(request, projectId, audit, out var principal) is { } denied) return denied;
    var name = body.Name?.Trim(); var adapter = body.Adapter?.Trim().ToLowerInvariant(); var secretReference = body.SecretReference?.Trim();
    if (string.IsNullOrWhiteSpace(name) || name.Length > 120 || string.IsNullOrWhiteSpace(adapter) || adapter.Length > 40 || string.IsNullOrWhiteSpace(secretReference) || !SecretReference.IsValid(secretReference))
        return Results.ValidationProblem(new Dictionary<string, string[]> { ["connection"] = ["Informe nome, adapter e referência de secret válida; valores de segredo não são aceitos."] });
    var created = await store.CreateConnectionAsync(projectId, name, adapter, secretReference, cancellationToken);
    if (created is null) return Results.NotFound();
    audit.Record(new(principal!.Subject, "connection.created", projectId, DateTimeOffset.UtcNow));
    return Results.Created($"/api/v1/connections/{created.Id}", created);
});
app.MapGet("/api/v1/projects/{projectId:guid}/graph", async (HttpRequest request, IAuditStore audit, Guid projectId, IMetadataStore store, IProjectInsightsStore insights, CancellationToken cancellationToken) =>
{
    if (ApiSecurity.Authorize(request, projectId, audit, out _) is { } denied) return denied;
    var project = (await store.ListProjectsAsync(cancellationToken)).SingleOrDefault(x => x.Id == projectId);
    if (project is null) return Results.NotFound();
    var artifact = await insights.GetAsync(projectId, cancellationToken);
    return Results.Ok(artifact is null ? new { nodes = new[] { new GraphNodeResponse(project.Id.ToString("D"), project.Name, "project") }, edges = Array.Empty<GraphEdgeResponse>() } : new { nodes = artifact.Nodes, edges = artifact.Edges });
});
app.MapGet("/api/v1/projects/{projectId:guid}/tests", async (HttpRequest request, IAuditStore audit, Guid projectId, IProjectInsightsStore insights, CancellationToken cancellationToken) =>
    ApiSecurity.Authorize(request, projectId, audit, out _) is { } denied ? denied : Results.Ok((await insights.GetAsync(projectId, cancellationToken))?.Tests ?? []));
app.MapGet("/api/v1/projects/{projectId:guid}/freshness", async (HttpRequest request, IAuditStore audit, Guid projectId, IProjectInsightsStore insights, CancellationToken cancellationToken) =>
    ApiSecurity.Authorize(request, projectId, audit, out _) is { } denied ? denied : Results.Ok((await insights.GetAsync(projectId, cancellationToken))?.Freshness ?? []));
app.MapPost("/api/v1/projects/{projectId:guid}/artifacts", async (HttpRequest request, IAuditStore audit, Guid projectId, ArtifactImportRequest body, IMetadataStore store, IProjectInsightsStore insights, CancellationToken cancellationToken) =>
{
    if (ApiSecurity.Authorize(request, projectId, audit, out var principal) is { } denied) return denied;
    if (!(await store.ListProjectsAsync(cancellationToken)).Any(project => project.Id == projectId)) return Results.NotFound();
    try { await insights.ImportAsync(projectId, body, cancellationToken); }
    catch (ArgumentException exception) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["artifacts"] = [exception.Message] }); }
    audit.Record(new(principal!.Subject, "artifacts.imported", projectId, DateTimeOffset.UtcNow));
    return Results.NoContent();
});
app.MapGet("/api/v1/projects/{projectId:guid}/schedules", async (HttpRequest request, IAuditStore audit, Guid projectId, IMetadataStore store, CancellationToken cancellationToken) =>
{
    if (ApiSecurity.Authorize(request, projectId, audit, out _) is { } denied) return denied;
    return Results.Ok(await store.ListSchedulesAsync(projectId, cancellationToken));
});
app.MapPost("/api/v1/projects/{projectId:guid}/schedules", async (HttpRequest request, IAuditStore audit, Guid projectId, CreateScheduleRequest body, IMetadataStore store, CancellationToken cancellationToken) =>
{
    if (ApiSecurity.Authorize(request, projectId, audit, out var principal) is { } denied) return denied;
    var cron = body.CronExpression?.Trim() ?? string.Empty;
    try { _ = new CronSchedule(cron); }
    catch (ArgumentException) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["cronExpression"] = ["Informe uma expressão cron suportada pelo scheduler (minuto/hora e campos de dia como *)."] }); }
    var created = await store.CreateScheduleAsync(projectId, cron, cancellationToken);
    if (created is null) return Results.NotFound();
    audit.Record(new(principal!.Subject, "schedule.created", projectId, DateTimeOffset.UtcNow));
    return Results.Created($"/api/v1/projects/{projectId}/schedules/{created.Id}", created);
});
app.MapPost("/api/v1/projects/{projectId:guid}/schedules/{scheduleId:guid}/run", async (HttpRequest request, IAuditStore audit, Guid projectId, Guid scheduleId, IMetadataStore store, CancellationToken cancellationToken) =>
{
    if (ApiSecurity.Authorize(request, projectId, audit, out var principal) is { } denied) return denied;
    var schedule = (await store.ListSchedulesAsync(projectId, cancellationToken)).SingleOrDefault(item => item.Id == scheduleId && item.Enabled);
    if (schedule is null) return Results.NotFound();
    var minute = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmm", System.Globalization.CultureInfo.InvariantCulture);
    var run = await store.CreateRunAsync(projectId, $"schedule:{scheduleId:D}:{minute}", cancellationToken);
    if (run is null) return Results.NotFound();
    audit.Record(new(principal!.Subject, "schedule.run.requested", projectId, DateTimeOffset.UtcNow));
    return Results.Accepted($"/api/v1/runs/{run.Id}", run);
});

var projects = app.MapGroup("/api/v1/projects");
projects.MapGet("/", async (HttpRequest request, IAuditStore audit, IMetadataStore store, CancellationToken cancellationToken) =>
{
    if (ApiSecurity.Authorize(request, null, audit, out var principal) is { } denied) return denied;
    var all = await store.ListProjectsAsync(cancellationToken);
    var visible = principal!.IsAdministrator ? all : all.Where(x => principal.ProjectIds.Contains(x.Id));
    if (!request.Query.ContainsKey("limit") && !request.Query.ContainsKey("cursor")) return Results.Ok(visible);
    try { var page = ApiPagination.Parse(request); return Results.Ok(ApiPagination.Slice(visible, page.Limit, x => x.CreatedAtUtc, x => x.Id, page.Before, page.BeforeId)); }
    catch (ArgumentException exception) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["cursor"] = [exception.Message] }); }
});
projects.MapPost("/", async (HttpRequest httpRequest, IAuditStore audit, CreateProjectRequest request, IMetadataStore store, CancellationToken cancellationToken) =>
{
    if (ApiSecurity.Authorize(httpRequest, null, audit, out _) is { } denied) return denied;
    var name = request.Name?.Trim();
    if (string.IsNullOrWhiteSpace(name) || name.Length > 120)
    {
        return Results.ValidationProblem(new Dictionary<string, string[]> { ["name"] = ["Informe um nome entre 1 e 120 caracteres."] });
    }

    string? projectRoot = null;
    if (!string.IsNullOrWhiteSpace(request.ProjectRoot))
    {
        try { projectRoot = ProjectRootPolicy.Validate(request.ProjectRoot); }
        catch (ArgumentException exception) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["projectRoot"] = [exception.Message] }); }
    }

    var project = await store.CreateProjectAsync(name, cancellationToken, projectRoot);
    audit.Record(new(httpRequest.Headers["X-DataBuildra-User"].ToString(), "project.created", project.Id, DateTimeOffset.UtcNow)); return Results.Created($"/api/v1/projects/{project.Id}", project);
});

app.MapPost("/api/v1/runs", async (HttpRequest httpRequest, IAuditStore audit, CreateRunRequest request, IMetadataStore store, IRunDispatcher dispatcher, CancellationToken cancellationToken) =>
{
    if (ApiSecurity.Authorize(httpRequest, request.ProjectId, audit, out _) is { } denied) return denied;
    if (request.ProjectId == Guid.Empty || string.IsNullOrWhiteSpace(request.IdempotencyKey) || request.IdempotencyKey.Length > 128)
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["projectId"] = ["Informe um projeto válido."],
            ["idempotencyKey"] = ["Informe uma chave de idempotência de até 128 caracteres."],
        });
    }

    var run = await store.CreateRunAsync(request.ProjectId, request.IdempotencyKey, cancellationToken);
    if (run is null) return Results.NotFound();
    var projectRoot = (await store.ListProjectsAsync(cancellationToken)).Single(project => project.Id == request.ProjectId).ProjectRoot;
    await dispatcher.DispatchAsync(run, projectRoot, cancellationToken);
    return Results.Accepted($"/api/v1/runs/{run.Id}", run);
});
app.MapGet("/api/v1/projects/{projectId:guid}/runs", async (HttpRequest request, IAuditStore audit, Guid projectId, IMetadataStore store, CancellationToken cancellationToken) =>
{
    if (ApiSecurity.Authorize(request, projectId, audit, out _) is { } denied) return denied;
    var all = await store.ListRunsAsync(projectId, cancellationToken);
    try { var page = ApiPagination.Parse(request); return Results.Ok(ApiPagination.Slice(all, page.Limit, x => x.CreatedAtUtc, x => x.Id, page.Before, page.BeforeId)); }
    catch (ArgumentException exception) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["cursor"] = [exception.Message] }); }
});
app.MapPost("/api/v1/runs/{runId:guid}/cancel", async (HttpRequest request, IAuditStore audit, Guid runId, IMetadataStore store, IRunDispatcher dispatcher, CancellationToken cancellationToken) =>
{
    var run = await store.GetRunAsync(runId, cancellationToken); if (run is null) return Results.NotFound();
    if (ApiSecurity.Authorize(request, run.ProjectId, audit, out _) is { } denied) return denied;
    var cancelled = await store.CancelRunAsync(runId, cancellationToken); if (cancelled is null) return Results.Conflict();
    await dispatcher.CancelAsync(runId, cancellationToken);
    return Results.Ok(cancelled);
});

app.MapGet("/api/v1/runs/{runId:guid}/events", async (HttpRequest request, IAuditStore audit, Guid runId, IMetadataStore store, HttpResponse response, CancellationToken cancellationToken) =>
{
    var run = await store.GetRunAsync(runId, cancellationToken);
    if (run is null)
    {
        response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }
    if (ApiSecurity.Authorize(request, run.ProjectId, audit, out _) is { } denied) { response.StatusCode = denied is IStatusCodeHttpResult status ? status.StatusCode ?? 403 : 403; return; }

    response.ContentType = "text/event-stream";
    response.Headers.CacheControl = "no-cache";
    await response.WriteAsync($"event: status\ndata: {{\"runId\":\"{run.Id}\",\"status\":\"{run.Status}\"}}\n\n", cancellationToken);
    await response.Body.FlushAsync(cancellationToken);
});

app.Run();

public partial class Program;
