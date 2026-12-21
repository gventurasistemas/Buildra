using DataBuildra.Worker;
using Dapper;
using Npgsql;

var connection = Environment.GetEnvironmentVariable("DATABUILDRA_POSTGRES_TEST_CONNECTION") ?? throw new InvalidOperationException();
var queue = new PostgresRunQueue(connection);
var claimed = await queue.ClaimAsync("crash-process", TimeSpan.FromSeconds(1), DateTimeOffset.UtcNow, default);
if (claimed is null) return 2;
Environment.Exit(137);
return 1;
