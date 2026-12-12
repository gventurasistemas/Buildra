using System.Collections.Immutable;
using DataBuildra.Adapters.Abstractions;
using DataBuildra.Core;
using Npgsql;
namespace DataBuildra.Adapters.PostgreSql;
public sealed class PostgreSqlDialect : IAdapterDialect
{ public string Name=>"postgres"; public string QuoteIdentifier(string identifier)=>$"\"{Identifier.Require(identifier)}\""; public string RenderRelation(AdapterRelation relation)=>$"{QuoteIdentifier(relation.Schema)}.{QuoteIdentifier(relation.Name)}"; }
public sealed class PostgreSqlAdapter(string connectionString) : IDataBuildraAdapter
{
 private readonly string _connectionString=string.IsNullOrWhiteSpace(connectionString)?throw new BuildException("A PostgreSQL connection string is required."):connectionString;
 public string Name=>"postgres"; public Version ContractVersion=>AdapterContract.Version; public AdapterCapabilities Capabilities {get;}=new(true,true,true,true,true,true,true,true); public IAdapterDialect Dialect {get;}=new PostgreSqlDialect();
 public async ValueTask<IAdapterSession> OpenSessionAsync(CancellationToken cancellationToken) { var connection=new NpgsqlConnection(_connectionString); try { await connection.OpenAsync(cancellationToken); return new Session(connection); } catch { await connection.DisposeAsync(); throw; } }
 public static string RenderTable(string schema,string table,string sql)=>$"CREATE TABLE {Q(schema)}.{Q(table)} AS {sql};";
 public static string RenderSeed(string schema,string table,IReadOnlyList<string> columns)=>$"TRUNCATE TABLE {Q(schema)}.{Q(table)}; INSERT INTO {Q(schema)}.{Q(table)} ({string.Join(", ",columns.Select(Q))}) VALUES (@p0);";
 public static string RenderSnapshot(string schema,string table,string source,string key,string checksum)=>$"BEGIN; UPDATE {Q(schema)}.{Q(table)} AS target SET valid_to_utc=CURRENT_TIMESTAMP AT TIME ZONE 'UTC' FROM ({source}) AS source WHERE target.{Q(key)}=source.{Q(key)} AND target.valid_to_utc IS NULL AND target.{Q(checksum)}<>source.{Q(checksum)}; COMMIT;";
 private static string Q(string value)=>$"\"{Identifier.Require(value)}\"";
 private sealed class Session(NpgsqlConnection connection):IAdapterSession
 { public async ValueTask<AdapterCommandResult> ExecuteAsync(AdapterCommand command,CancellationToken token){await using var c=Cmd(command);return new(await c.ExecuteNonQueryAsync(token));} public async ValueTask<ImmutableArray<AdapterRow>> QueryAsync(AdapterCommand command,CancellationToken token){await using var c=Cmd(command);await using var r=await c.ExecuteReaderAsync(token);var b=ImmutableArray.CreateBuilder<AdapterRow>();while(await r.ReadAsync(token)){var v=ImmutableDictionary.CreateBuilder<string,object?>();for(var i=0;i<r.FieldCount;i++)v.Add(r.GetName(i),r.IsDBNull(i)?null:r.GetValue(i));b.Add(new(v.ToImmutable()));}return b.ToImmutable();} public ValueTask<CatalogRelation?> GetRelationAsync(AdapterRelation relation,CancellationToken token)=>ValueTask.FromResult<CatalogRelation?>(null); public async ValueTask<IAdapterTransaction> BeginTransactionAsync(CancellationToken token)=>new Tx(await connection.BeginTransactionAsync(token)); public ValueTask DisposeAsync()=>connection.DisposeAsync(); private NpgsqlCommand Cmd(AdapterCommand command){var c=new NpgsqlCommand(command.Sql,connection);foreach(var p in command.Parameters)c.Parameters.AddWithValue(p.Name,p.Value??DBNull.Value);return c;} }
 private sealed class Tx(NpgsqlTransaction transaction):IAdapterTransaction { public async ValueTask CommitAsync(CancellationToken t){await transaction.CommitAsync(t);await transaction.DisposeAsync();} public async ValueTask RollbackAsync(CancellationToken t){await transaction.RollbackAsync(t);await transaction.DisposeAsync();} public ValueTask DisposeAsync()=>transaction.DisposeAsync(); }
}
