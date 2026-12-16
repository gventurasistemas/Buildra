using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DataBuildra.Core;
using DataBuildra.Sdk;
using Microsoft.Data.Sqlite;

namespace DataBuildra.State;

public sealed class SqliteStateStore : IStateStore
{
    private static readonly JsonSerializerOptions Json = new();
    private readonly string _connectionString;
    public SqliteStateStore(string path)
    {
        var fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath) ?? throw new BuildException("State directory is required."));
        _connectionString = new SqliteConnectionStringBuilder { DataSource = fullPath, Mode = SqliteOpenMode.ReadWriteCreate, Pooling = false, DefaultTimeout = 30 }.ToString();
        using var connection = new SqliteConnection(_connectionString); connection.Open(); using var command = connection.CreateCommand(); command.CommandText = "CREATE TABLE IF NOT EXISTS snapshots (version TEXT PRIMARY KEY NOT NULL, payload TEXT NOT NULL, recorded_at_utc TEXT NOT NULL); CREATE INDEX IF NOT EXISTS ix_snapshots_recorded_at ON snapshots(recorded_at_utc);"; command.ExecuteNonQuery();
    }
    public async ValueTask<StateSnapshot?> ReadAsync(string version, CancellationToken cancellationToken)
    { await using var connection=new SqliteConnection(_connectionString); await connection.OpenAsync(cancellationToken); await using var command=connection.CreateCommand(); command.CommandText="SELECT payload FROM snapshots WHERE version=@version;"; command.Parameters.AddWithValue("@version",version); var value=await command.ExecuteScalarAsync(cancellationToken); return value is string json ? JsonSerializer.Deserialize<StateSnapshot>(json,Json) : null; }
    public async ValueTask WriteAsync(StateSnapshot snapshot, CancellationToken cancellationToken)
    { await using var connection=new SqliteConnection(_connectionString); await connection.OpenAsync(cancellationToken); await using var transaction=(SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken); await using var command=connection.CreateCommand(); command.Transaction=transaction; command.CommandText="INSERT INTO snapshots(version,payload,recorded_at_utc) VALUES(@version,@payload,@recorded) ON CONFLICT(version) DO UPDATE SET payload=excluded.payload,recorded_at_utc=excluded.recorded_at_utc;"; command.Parameters.AddWithValue("@version",snapshot.Version); command.Parameters.AddWithValue("@payload",JsonSerializer.Serialize(snapshot,Json)); command.Parameters.AddWithValue("@recorded",DateTimeOffset.UtcNow.ToString("O")); await command.ExecuteNonQueryAsync(cancellationToken); await transaction.CommitAsync(cancellationToken); }
}

public static class StatePlanner
{
    public static ImmutableDictionary<string,string> Fingerprints(IEnumerable<CompiledModel> models, string projectName, string adapter, string compilerVersion)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectName);
        var materialized = models.ToArray();
        var nodes = materialized.Select(model => new CompiledNode(
            new NodeId(projectName, NodeKind.Model, model.Model.Name),
            model.Sql,
            model.Dependencies.Select(dependency => new NodeId(projectName, NodeKind.Model, dependency)).ToImmutableArray()));
        return Fingerprints(nodes, adapter, compilerVersion);
    }
    public static ImmutableDictionary<string,string> Fingerprints(IEnumerable<CompiledNode> nodes,string adapter,string compilerVersion)
    { var result=new Dictionary<string,string>(StringComparer.Ordinal); foreach(var node in nodes.OrderBy(node=>node.Id.Value,StringComparer.Ordinal)) { var dependencies=node.Dependencies.OrderBy(id=>id.Value,StringComparer.Ordinal).Select(id=>result.TryGetValue(id.Value,out var hash)?hash:id.Value); result.Add(node.Id.Value,Hash(string.Join("\u001f",node.Sql,adapter,compilerVersion,string.Join("\u001f",dependencies)))); } return result.ToImmutableDictionary(StringComparer.Ordinal); }
    public static ImmutableArray<NodeId> Modified(StateSnapshot? prior,ImmutableDictionary<string,string> current,IEnumerable<NodeId> nodes) => nodes.Where(node=>prior?.Hashes is null||!prior.Hashes.TryGetValue(node.Value,out var hash)||!string.Equals(hash,current[node.Value],StringComparison.Ordinal)).ToImmutableArray();
    public static ImmutableArray<string> Retryable(IReadOnlyList<NodeResult> results,IReadOnlyDictionary<string,IReadOnlyList<string>> children)
    { var selected=new HashSet<string>(results.Where(result=>result.Status==NodeStatus.Failed).Select(result=>result.Name),StringComparer.Ordinal); var queue=new Queue<string>(selected); while(queue.TryDequeue(out var name)) if(children.TryGetValue(name,out var descendants)) foreach(var child in descendants) if(selected.Add(child)) queue.Enqueue(child); return selected.OrderBy(name=>name,StringComparer.Ordinal).ToImmutableArray(); }
    public static Relation ResolveDeferred(StateSnapshot state, NodeId node)
    { ArgumentNullException.ThrowIfNull(state);ArgumentNullException.ThrowIfNull(node);if(state.Relations is null||!state.Relations.TryGetValue(node.Value,out var relation))throw new BuildException($"Deferred relation is unavailable for {node.Value}.");return relation.ToRelation(); }
    public static IReadOnlyDictionary<string, Relation> DeferredModelRelations(StateSnapshot state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.Relations is null) throw new BuildException("Deferred state contains no relations.");
        var result = new Dictionary<string, Relation>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in state.Relations)
        {
            var parts = pair.Key.Split('.', StringSplitOptions.None);
            if (parts.Length != 3 || !Enum.TryParse<NodeKind>(parts[1], true, out var kind)) throw new BuildException($"Deferred relation has an invalid node identifier: {pair.Key}.");
            var node = new NodeId(parts[0], kind, parts[2]);
            if (kind != NodeKind.Model) continue;
            if (!result.TryAdd(node.Name, ResolveDeferred(state, node))) throw new BuildException($"Deferred state has duplicate model relation: {node.Name}.");
        }
        return result;
    }
    private static string Hash(string value)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
}
