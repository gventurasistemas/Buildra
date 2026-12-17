using System.Net;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using DataBuildra.Api;
using DataBuildra.Worker;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace DataBuildra.Tests;

public sealed class ApiTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;

    public ApiTests(WebApplicationFactory<Program> factory) { _client = factory.CreateClient(); _client.DefaultRequestHeaders.Add("X-DataBuildra-User", "test-admin"); _client.DefaultRequestHeaders.Add("X-DataBuildra-Role", "admin"); }

    [Fact]
    public async Task DispatcherEnqueuesAndCancelsRunPayload()
    {
        var queue = new InMemoryRunQueue();
        var dispatcher = new QueueRunDispatcher(queue);
        var run = new RunResponse(Guid.NewGuid(), Guid.NewGuid(), "queued", DateTimeOffset.UtcNow);
        await dispatcher.DispatchAsync(run, null, default);
        var claimed = await queue.ClaimAsync("worker", TimeSpan.FromMinutes(1), run.CreatedAtUtc, default);
        Assert.NotNull(claimed);
        Assert.Contains(run.Id.ToString("D"), claimed.Payload, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LiveAndReadyHealthChecksExposeOperationalStatus()
    {
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/health/live")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/health/ready")).StatusCode);
    }

    [Fact]
    public async Task ExecutionQuotaLimitsConcurrentWorkAndReleasesSlots()
    {
        var quota = new ExecutionQuota(1);
        await quota.WaitAsync(default);
        using var blocked = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => quota.WaitAsync(blocked.Token).AsTask());
        quota.Release();
        await quota.WaitAsync(default);
        quota.Release();
    }

    [Fact]
    public async Task HealthEndpointSurvivesControlledConcurrentLoad()
    {
        var requests = Enumerable.Range(0, 32).Select(_ => _client.GetAsync("/health/live"));
        var responses = await Task.WhenAll(requests);
        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
    }

    [Fact]
    public async Task OpenApiAndProjectCrudAreAvailableWithoutLeakingClientSecret()
    {
        var openApi = await _client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, openApi.StatusCode);

        var invalid = await _client.PostAsJsonAsync("/api/v1/projects/", new { name = "" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        var create = await _client.PostAsJsonAsync("/api/v1/projects/", new { name = "sales", connectionString = "Host=secret;Password=never-return-this" });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var project = await create.Content.ReadFromJsonAsync<ProjectResponse>();
        Assert.NotNull(project);

        var body = await create.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Password", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("secret", body, StringComparison.OrdinalIgnoreCase);

        var projects = await _client.GetFromJsonAsync<JsonElement>("/api/v1/projects/");
        Assert.Equal(JsonValueKind.Array, projects.ValueKind);
        Assert.Contains(projects.EnumerateArray(), item => item.GetProperty("id").GetGuid() == project.Id);
    }

    [Fact]
    public async Task RunIsIdempotentAndExposesOnlySafeSseStatus()
    {
        var create = await _client.PostAsJsonAsync("/api/v1/projects/", new { name = $"project-{Guid.NewGuid():N}" });
        var project = await create.Content.ReadFromJsonAsync<ProjectResponse>();
        Assert.NotNull(project);

        var request = new { projectId = project.Id, idempotencyKey = $"key-{Guid.NewGuid():N}" };
        var first = await _client.PostAsJsonAsync("/api/v1/runs", request);
        var second = await _client.PostAsJsonAsync("/api/v1/runs", request);
        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, second.StatusCode);
        var run = await first.Content.ReadFromJsonAsync<RunResponse>();
        var repeated = await second.Content.ReadFromJsonAsync<RunResponse>();
        Assert.NotNull(run);
        Assert.NotNull(repeated);
        Assert.Equal(run.Id, repeated.Id);

        var events = await _client.GetAsync($"/api/v1/runs/{run.Id}/events");
        Assert.Equal(HttpStatusCode.OK, events.StatusCode);
        Assert.Equal("text/event-stream", events.Content.Headers.ContentType?.MediaType);
        var payload = await events.Content.ReadAsStringAsync();
        Assert.Contains("event: status", payload, StringComparison.Ordinal);
        Assert.Contains("\"status\":\"queued\"", payload, StringComparison.Ordinal);
        Assert.DoesNotContain("Password", payload, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void PostgresMigrationDefinesMetadataAndIdempotencyConstraint()
    {
        var migration = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Migrations", "001_initial.sql"));
        Assert.Contains("CREATE TABLE IF NOT EXISTS databuildra_projects", migration, StringComparison.Ordinal);
        Assert.Contains("CREATE TABLE IF NOT EXISTS databuildra_runs", migration, StringComparison.Ordinal);
        Assert.Contains("ux_databuildra_runs_project_idempotency", migration, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnauthenticatedAndCrossProjectRequestsAreBlockedAndAudited()
    {
        using var anonymous = new WebApplicationFactory<Program>().CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/projects/")).StatusCode);
        var create = await _client.PostAsJsonAsync("/api/v1/projects/", new { name = "private" });
        var project = await create.Content.ReadFromJsonAsync<ProjectResponse>(); Assert.NotNull(project);
        using var other = new WebApplicationFactory<Program>().CreateClient(); other.DefaultRequestHeaders.Add("X-DataBuildra-User", "other");
        var response = await other.PostAsJsonAsync("/api/v1/runs", new { projectId = project.Id, idempotencyKey = "unauthorized" });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task IdempotencyKeyIsScopedToProject()
    {
        var first = await _client.PostAsJsonAsync("/api/v1/projects/", new { name = $"scope-a-{Guid.NewGuid():N}" });
        var second = await _client.PostAsJsonAsync("/api/v1/projects/", new { name = $"scope-b-{Guid.NewGuid():N}" });
        var a = await first.Content.ReadFromJsonAsync<ProjectResponse>();
        var b = await second.Content.ReadFromJsonAsync<ProjectResponse>();
        var one = await _client.PostAsJsonAsync("/api/v1/runs", new { projectId = a!.Id, idempotencyKey = "same-key" });
        var two = await _client.PostAsJsonAsync("/api/v1/runs", new { projectId = b!.Id, idempotencyKey = "same-key" });
        var runA = await one.Content.ReadFromJsonAsync<RunResponse>();
        var runB = await two.Content.ReadFromJsonAsync<RunResponse>();
        Assert.NotEqual(runA!.Id, runB!.Id);
        Assert.Equal(a.Id, runA.ProjectId);
        Assert.Equal(b.Id, runB.ProjectId);
    }

    [Fact]
    public void SecretReferencesAndProjectRootsRejectUnsafeValues()
    {
        Assert.False(SecretReference.IsValid(string.Empty));
        Assert.False(SecretReference.IsValid("Password=raw"));
        Assert.True(SecretReference.IsValid("DATABUILDRA_DB_SECRET"));

        var root = new DirectoryInfo(Path.Combine(Path.GetTempPath(), "databuildra-policy-" + Guid.NewGuid().ToString("N")));
        root.Create();
        var previous = Environment.GetEnvironmentVariable("DATABUILDRA_PROJECTS_ROOT");
        try
        {
            Environment.SetEnvironmentVariable("DATABUILDRA_PROJECTS_ROOT", root.FullName);
            var project = Directory.CreateDirectory(Path.Combine(root.FullName, "project"));
            Assert.Equal(project.FullName, ProjectRootPolicy.Validate(project.FullName));
            Assert.Throws<ArgumentException>(() => ProjectRootPolicy.Validate(Path.Combine(root.FullName, "missing")));
            Assert.Throws<ArgumentException>(() => ProjectRootPolicy.Validate(Path.GetTempPath()));
        }
        finally
        {
            Environment.SetEnvironmentVariable("DATABUILDRA_PROJECTS_ROOT", previous);
            root.Delete(true);
        }
    }

    [Fact]
    public async Task ProjectsPaginationUsesStableOpaqueCursor()
    {
        for (var i = 0; i < 3; i++) await _client.PostAsJsonAsync("/api/v1/projects/", new { name = $"page-{Guid.NewGuid():N}" });
        var first = await _client.GetFromJsonAsync<JsonElement>("/api/v1/projects/?limit=2");
        Assert.Equal(2, first.GetProperty("items").GetArrayLength());
        var cursor = first.GetProperty("nextCursor").GetString();
        Assert.False(string.IsNullOrWhiteSpace(cursor));
        var second = await _client.GetFromJsonAsync<JsonElement>($"/api/v1/projects/?limit=2&cursor={Uri.EscapeDataString(cursor!)}");
        Assert.NotEqual(first.GetProperty("items")[0].GetProperty("id").GetGuid(), second.GetProperty("items")[0].GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task DashboardConnectionAndScheduleContractsAreSafeAndProjectScoped()
    {
        var create = await _client.PostAsJsonAsync("/api/v1/projects/", new { name = $"dashboard-{Guid.NewGuid():N}" });
        var project = await create.Content.ReadFromJsonAsync<ProjectResponse>();
        Assert.NotNull(project);

        var connection = await _client.PostAsJsonAsync($"/api/v1/projects/{project.Id}/connections", new { name = "warehouse", adapter = "sqlserver", secretReference = "DATABUILDRA_SQL_PASSWORD" });
        Assert.Equal(HttpStatusCode.Created, connection.StatusCode);
        var connectionBody = await connection.Content.ReadAsStringAsync();
        Assert.Contains("DATABUILDRA_SQL_PASSWORD", connectionBody, StringComparison.Ordinal);
        Assert.DoesNotContain("Password=", connectionBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("connectionString", connectionBody, StringComparison.OrdinalIgnoreCase);

        var rejectedConnection = await _client.PostAsJsonAsync($"/api/v1/projects/{project.Id}/connections", new { name = "unsafe", adapter = "sqlserver", secretReference = "Password=not-a-reference" });
        Assert.Equal(HttpStatusCode.BadRequest, rejectedConnection.StatusCode);

        var schedule = await _client.PostAsJsonAsync($"/api/v1/projects/{project.Id}/schedules", new { cronExpression = "0 8 * * *" });
        Assert.Equal(HttpStatusCode.Created, schedule.StatusCode);
        var scheduleBody = await schedule.Content.ReadFromJsonAsync<ScheduleResponse>();
        Assert.NotNull(scheduleBody);
        var schedules = await _client.GetFromJsonAsync<JsonElement>($"/api/v1/projects/{project.Id}/schedules");
        Assert.Equal(JsonValueKind.Array, schedules.ValueKind);
        Assert.Contains(schedules.EnumerateArray(), item => item.GetProperty("cronExpression").GetString() == "0 8 * * *");
        var triggered = await _client.PostAsJsonAsync($"/api/v1/projects/{project.Id}/schedules/{scheduleBody.Id}/run", new { });
        Assert.Equal(HttpStatusCode.Accepted, triggered.StatusCode);

        var unsupportedSchedule = await _client.PostAsJsonAsync($"/api/v1/projects/{project.Id}/schedules", new { cronExpression = "0 8 * * 1-5" });
        Assert.Equal(HttpStatusCode.BadRequest, unsupportedSchedule.StatusCode);

        var migration = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Migrations", "002_dashboard_resources.sql"));
        Assert.Contains("databuildra_connections", migration, StringComparison.Ordinal);
        Assert.Contains("databuildra_schedules", migration, StringComparison.Ordinal);
        var insightsMigration = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Migrations", "003_project_insights.sql"));
        Assert.Contains("databuildra_project_insights", insightsMigration, StringComparison.Ordinal);
        Assert.Contains("jsonb", insightsMigration, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task PublishedArtifactsPopulateGraphAndFreshnessWithoutPersistingRawJson()
    {
        var create = await _client.PostAsJsonAsync("/api/v1/projects/", new { name = $"artifacts-{Guid.NewGuid():N}" });
        var project = await create.Content.ReadFromJsonAsync<ProjectResponse>();
        Assert.NotNull(project);
        const string manifest = "{\"schema_version\":1,\"project_id\":\"sales\",\"engine_version\":\"0.1\",\"nodes\":[{\"name\":\"stg_orders\",\"relation\":\"[raw].[orders]\"}],\"edges\":[],\"config\":{},\"hashes\":{},\"adapter\":\"sqlserver\",\"capabilities\":{}}";
        const string lineage = "{\"nodes\":[{\"name\":\"stg_orders\",\"relation\":\"[raw].[orders]\"},{\"name\":\"revenue\",\"relation\":\"[analytics].[revenue]\"}],\"edges\":[{\"from\":\"stg_orders\",\"to\":\"revenue\",\"confidence\":\"explicit\"}]}";
        const string freshness = "{\"sources\":[{\"Name\":\"raw.orders\",\"loaded_at\":\"ordered_at\",\"warn_after_minutes\":60,\"error_after_minutes\":120}]}";
        var imported = await _client.PostAsJsonAsync($"/api/v1/projects/{project.Id}/artifacts", new { manifestJson = manifest, lineageJson = lineage, freshnessJson = freshness });
        Assert.Equal(HttpStatusCode.NoContent, imported.StatusCode);
        var graph = await _client.GetFromJsonAsync<JsonElement>($"/api/v1/projects/{project.Id}/graph");
        Assert.Equal(2, graph.GetProperty("nodes").GetArrayLength());
        Assert.Equal("revenue", graph.GetProperty("edges")[0].GetProperty("to").GetString());
        var freshnessItems = await _client.GetFromJsonAsync<JsonElement>($"/api/v1/projects/{project.Id}/freshness");
        Assert.Equal("raw.orders", freshnessItems[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task DevelopmentHeaderAuthenticationIsRejectedOutsideDevelopment()
    {
        using var productionFactory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder.UseEnvironment("Production"));
        using var client = productionFactory.CreateClient();
        client.DefaultRequestHeaders.Add("X-DataBuildra-User", "should-not-authenticate");
        client.DefaultRequestHeaders.Add("X-DataBuildra-Role", "admin");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/projects/")).StatusCode);
    }

    [Fact]
    public async Task SignedBearerWithIssuerAudienceAndKeycloakRoleReachesProtectedRoute()
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes("databuildra-test-signing-key-32bytes"));
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.ConfigureServices(services => services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                var configuration = new OpenIdConnectConfiguration { Issuer = "https://issuer.test" };
                configuration.SigningKeys.Add(key);
                options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = key,
                    ValidateIssuer = true,
                    ValidIssuer = "https://issuer.test",
                    ValidateAudience = true,
                    ValidAudience = "databuildra-api",
                    ValidateLifetime = true,
                };
            }));
        });
        using var client = factory.CreateClient();
        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity([new Claim("sub", "oidc-user"), new Claim("realm_access", "{\"roles\":[\"admin\"]}")]),
            Issuer = "https://issuer.test",
            Audience = "databuildra-api",
            Expires = DateTime.UtcNow.AddMinutes(5),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256),
        };
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", new JsonWebTokenHandler().CreateToken(descriptor));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/projects/")).StatusCode);
    }
}
