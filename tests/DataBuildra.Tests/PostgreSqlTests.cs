using System.Collections.Immutable;
using DataBuildra.Adapters.PostgreSql;
using DataBuildra.Adapters.Abstractions;
using DataBuildra.Compiler;
using DataBuildra.Core;
using Xunit;
namespace DataBuildra.Tests;
public sealed class PostgreSqlTests
{
 [Fact] public void DialectAndPlansUsePostgresQuotingAndTransactions(){var dialect=new PostgreSqlDialect();Assert.Equal("\"sales\".\"orders\"",dialect.RenderRelation(new AdapterRelation("sales","orders")));Assert.Contains("CREATE TABLE \"sales\".\"orders\"",PostgreSqlAdapter.RenderTable("sales","orders","SELECT 1"));Assert.Contains("TRUNCATE TABLE",PostgreSqlAdapter.RenderSeed("sales","orders",["id"]));Assert.Contains("BEGIN; UPDATE",PostgreSqlAdapter.RenderSnapshot("snap","history","SELECT id, checksum FROM raw","id","checksum"));}

 [Fact] public async Task PhysicalEphemeralCteMaterializesWithoutPhysicalDependencyAsync(){var connection=Environment.GetEnvironmentVariable("DATABUILDRA_POSTGRES_TEST_CONNECTION")??throw new InvalidOperationException("DATABUILDRA_POSTGRES_TEST_CONNECTION is required for the physical PostgreSQL suite.");var schema="hf06_"+Guid.NewGuid().ToString("N")[..12];var adapter=new PostgreSqlAdapter(connection);await using var session=await adapter.OpenSessionAsync(default);try{var baseModel=new Model("base","models/base.sql",new Relation(schema,"base"),Materialization.Ephemeral,"SELECT 1 AS id, 'quoted; value' AS marker",[]);var consumer=new Model("consumer","models/consumer.sql",new Relation(schema,"consumer"),Materialization.Table,"WITH extra AS (SELECT id, marker FROM {{ ref('base') }}) SELECT * FROM extra",[]);var plan=ModelCompiler.Compile(new Project("demo",".","dev",[baseModel,consumer],new Dictionary<string,Relation>()),adapterName:"postgres");await adapter.MaterializeAsync(plan.Single(model=>model.Model.Name=="consumer"),default);Assert.Null(await session.GetRelationAsync(new AdapterRelation(schema,"base"),default));Assert.Equal("quoted; value",Convert.ToString(Assert.Single(await session.QueryAsync(Command($"SELECT marker FROM \"{schema}\".\"consumer\""),default)).Values["marker"],System.Globalization.CultureInfo.InvariantCulture));}finally{await session.ExecuteAsync(Command($"DROP SCHEMA IF EXISTS \"{schema}\" CASCADE"),default);}}

 [Fact]
 public async Task PhysicalSessionCatalogTransactionAndViewMaterializationAsync()
 {
     var connection=Environment.GetEnvironmentVariable("DATABUILDRA_POSTGRES_TEST_CONNECTION")??throw new InvalidOperationException("DATABUILDRA_POSTGRES_TEST_CONNECTION is required for the physical PostgreSQL suite.");
     var schema="p2823_"+Guid.NewGuid().ToString("N")[..12]; var relation=new AdapterRelation(schema,"orders"); var adapter=new PostgreSqlAdapter(connection);
     await using var session=await adapter.OpenSessionAsync(default);
     try
     {
         await session.ExecuteAsync(Command($"CREATE SCHEMA \"{schema}\"; CREATE TABLE \"{schema}\".\"orders\" (id integer NOT NULL, amount numeric NULL);"),default);
         var catalog=await session.GetRelationAsync(relation,default); Assert.Equal(CatalogRelationKind.Table,catalog!.Kind); Assert.Equal(["id","amount"],catalog.Columns.Select(column=>column.Name));
         await using(var rollback=await session.BeginTransactionAsync(default)){await session.ExecuteAsync(Command($"INSERT INTO \"{schema}\".\"orders\" VALUES (1, 10)"),default);await rollback.RollbackAsync(default);} Assert.Empty(await session.QueryAsync(Command($"SELECT id FROM \"{schema}\".\"orders\""),default));
         await using(var commit=await session.BeginTransactionAsync(default)){await session.ExecuteAsync(Command($"INSERT INTO \"{schema}\".\"orders\" VALUES (2, 20)"),default);await commit.CommitAsync(default);} Assert.Equal(2,Convert.ToInt32(Assert.Single(await session.QueryAsync(Command($"SELECT id FROM \"{schema}\".\"orders\""),default)).Values["id"],System.Globalization.CultureInfo.InvariantCulture));
         var model=new Model("orders_view","models/orders_view.sql",new Relation(schema,"orders_view"),Materialization.View,$"SELECT id, amount FROM \"{schema}\".\"orders\"",[]); await adapter.MaterializeAsync(new CompiledModel(model,model.Sql,[]),default); Assert.Equal(2,Convert.ToInt32(Assert.Single(await session.QueryAsync(Command($"SELECT id FROM \"{schema}\".\"orders_view\""),default)).Values["id"],System.Globalization.CultureInfo.InvariantCulture));
     }
     finally { await session.ExecuteAsync(Command($"DROP SCHEMA IF EXISTS \"{schema}\" CASCADE"),default); }
 }

 [Fact]
 public async Task PhysicalIncrementalStrategiesUseKeysAndPreserveDataAsync()
 {
     var connection=Environment.GetEnvironmentVariable("DATABUILDRA_POSTGRES_TEST_CONNECTION")??throw new InvalidOperationException("DATABUILDRA_POSTGRES_TEST_CONNECTION is required for the physical PostgreSQL suite.");
     var schema="p2824_"+Guid.NewGuid().ToString("N")[..12]; var adapter=new PostgreSqlAdapter(connection);
     await using var session=await adapter.OpenSessionAsync(default);
     try
     {
         var first=Incremental(schema,"SELECT 1 AS id, 10 AS amount",IncrementalStrategy.Append,[]); await adapter.MaterializeAsync(first,default);
         var update=Incremental(schema,"SELECT 1 AS id, 11 AS amount UNION ALL SELECT 2, 20",IncrementalStrategy.Upsert,["id"]); await adapter.MaterializeAsync(update,default);
         var rows=await session.QueryAsync(Command($"SELECT id, amount FROM \"{schema}\".\"orders\" ORDER BY id"),default); Assert.Equal(["1:11","2:20"],rows.Select(row=>$"{row.Values["id"]}:{row.Values["amount"]}"));
         var duplicate=Incremental(schema,"SELECT 3 AS id, 30 AS amount UNION ALL SELECT 3, 31",IncrementalStrategy.DeleteInsert,["id"]); await Assert.ThrowsAsync<BuildException>(()=>adapter.MaterializeAsync(duplicate,default));
         Assert.Equal(2,(await session.QueryAsync(Command($"SELECT id FROM \"{schema}\".\"orders\""),default)).Length);
         var refresh=Incremental(schema,"SELECT 4 AS id, 40 AS amount",IncrementalStrategy.Append,[],true); await adapter.MaterializeAsync(refresh,default);
         Assert.Equal("4",Convert.ToString(Assert.Single(await session.QueryAsync(Command($"SELECT id FROM \"{schema}\".\"orders\""),default)).Values["id"],System.Globalization.CultureInfo.InvariantCulture));
     }
     finally { await session.ExecuteAsync(Command($"DROP SCHEMA IF EXISTS \"{schema}\" CASCADE"),default); }
 }

 [Fact]
 public async Task PhysicalFreshnessReadsUtcSourceTimestampAsync()
 {
     var connection=Environment.GetEnvironmentVariable("DATABUILDRA_POSTGRES_TEST_CONNECTION")??throw new InvalidOperationException("DATABUILDRA_POSTGRES_TEST_CONNECTION is required for the physical PostgreSQL suite."); var schema="p2826_"+Guid.NewGuid().ToString("N")[..12]; var adapter=new PostgreSqlAdapter(connection); await using var session=await adapter.OpenSessionAsync(default);
     try { await session.ExecuteAsync(Command($"CREATE SCHEMA \"{schema}\"; CREATE TABLE \"{schema}\".\"orders\" (loaded_at timestamptz); INSERT INTO \"{schema}\".\"orders\" VALUES ('2026-12-14 10:00:00+00')"),default); var source=new SourceDefinition("raw.orders",new Relation(schema,"orders"),new FreshnessPolicy("loaded_at",TimeSpan.FromHours(1),TimeSpan.FromHours(2))); Assert.Equal(new DateTimeOffset(2026,12,14,10,0,0,TimeSpan.Zero),await adapter.GetFreshnessAsync(source,default)); }
     finally { await session.ExecuteAsync(Command($"DROP SCHEMA IF EXISTS \"{schema}\" CASCADE"),default); }
 }

 [Fact]
 public async Task PhysicalSeedInfersTypesAndReplacesRowsAsync()
 {
     var connection=Environment.GetEnvironmentVariable("DATABUILDRA_POSTGRES_TEST_CONNECTION")??throw new InvalidOperationException("DATABUILDRA_POSTGRES_TEST_CONNECTION is required for the physical PostgreSQL suite."); var schema="p2826seed_"+Guid.NewGuid().ToString("N")[..12]; var adapter=new PostgreSqlAdapter(connection); await using var session=await adapter.OpenSessionAsync(default);
     try { await adapter.ReplaceSeedAsync(new SeedDocument("orders",["id","amount","active"],[["1","1.5","true"],["2","2.5","false"]],"a"),schema,default);var relation=await session.GetRelationAsync(new AdapterRelation(schema,"orders"),default);Assert.Equal(["id","amount","active"],relation!.Columns.Select(column=>column.Name));await adapter.ReplaceSeedAsync(new SeedDocument("orders",["id","amount","active"],[["3","3.5","true"]],"b"),schema,default);Assert.Equal("3",Convert.ToString(Assert.Single(await session.QueryAsync(Command($"SELECT id FROM \"{schema}\".\"orders\""),default)).Values["id"],System.Globalization.CultureInfo.InvariantCulture)); }
     finally { await session.ExecuteAsync(Command($"DROP SCHEMA IF EXISTS \"{schema}\" CASCADE"),default); }
 }

 [Fact]
 public async Task PhysicalSnapshotCapturesChangeAndTombstoneAsync()
 {
     var connection=Environment.GetEnvironmentVariable("DATABUILDRA_POSTGRES_TEST_CONNECTION")??throw new InvalidOperationException("DATABUILDRA_POSTGRES_TEST_CONNECTION is required for the physical PostgreSQL suite."); var schema="p2826snap_"+Guid.NewGuid().ToString("N")[..12]; var adapter=new PostgreSqlAdapter(connection); await using var session=await adapter.OpenSessionAsync(default);
     try { await session.ExecuteAsync(Command($"CREATE SCHEMA \"{schema}\"; CREATE TABLE \"{schema}\".\"history\" (id integer, checksum text, valid_from_utc timestamptz, valid_to_utc timestamptz, is_deleted boolean)"),default);await adapter.ApplySnapshotAsync(schema,"history","SELECT 1 AS id, 'a' AS checksum","id","checksum",SnapshotDeletePolicy.Tombstone,default);await adapter.ApplySnapshotAsync(schema,"history","SELECT 1 AS id, 'a' AS checksum","id","checksum",SnapshotDeletePolicy.Tombstone,default);Assert.Single(await session.QueryAsync(Command($"SELECT id FROM \"{schema}\".\"history\""),default));await adapter.ApplySnapshotAsync(schema,"history","SELECT 1 AS id, 'b' AS checksum","id","checksum",SnapshotDeletePolicy.Tombstone,default);Assert.Equal(2,(await session.QueryAsync(Command($"SELECT id FROM \"{schema}\".\"history\""),default)).Length);await adapter.ApplySnapshotAsync(schema,"history","SELECT * FROM (SELECT 1 AS id, 'b' AS checksum) AS source WHERE FALSE","id","checksum",SnapshotDeletePolicy.Tombstone,default);var active=await session.QueryAsync(Command($"SELECT checksum, is_deleted FROM \"{schema}\".\"history\" WHERE valid_to_utc IS NULL"),default);Assert.True(Convert.ToBoolean(Assert.Single(active).Values["is_deleted"],System.Globalization.CultureInfo.InvariantCulture)); }
     finally { await session.ExecuteAsync(Command($"DROP SCHEMA IF EXISTS \"{schema}\" CASCADE"),default); }
 }

 [Fact]
 public async Task PhysicalTimestampSnapshotIgnoresOlderSourceAndCreatesTargetAsync()
 {
     var connection=Environment.GetEnvironmentVariable("DATABUILDRA_POSTGRES_TEST_CONNECTION")??throw new InvalidOperationException("DATABUILDRA_POSTGRES_TEST_CONNECTION is required for the physical PostgreSQL suite."); var schema="p2826time_"+Guid.NewGuid().ToString("N")[..12]; var adapter=new PostgreSqlAdapter(connection); await using var session=await adapter.OpenSessionAsync(default);
     try { await adapter.ApplySnapshotAsync(schema,"history","SELECT 1 AS id, TIMESTAMPTZ '2026-12-14 10:00:00+00' AS updated_at","id","updated_at",SnapshotDeletePolicy.Ignore,SnapshotStrategy.Timestamp,default);await adapter.ApplySnapshotAsync(schema,"history","SELECT 1 AS id, TIMESTAMPTZ '2026-12-14 09:00:00+00' AS updated_at","id","updated_at",SnapshotDeletePolicy.Ignore,SnapshotStrategy.Timestamp,default);Assert.Single(await session.QueryAsync(Command($"SELECT id FROM \"{schema}\".\"history\""),default));await adapter.ApplySnapshotAsync(schema,"history","SELECT 1 AS id, TIMESTAMPTZ '2026-12-14 11:00:00+00' AS updated_at","id","updated_at",SnapshotDeletePolicy.Ignore,SnapshotStrategy.Timestamp,default);Assert.Equal(2,(await session.QueryAsync(Command($"SELECT id FROM \"{schema}\".\"history\""),default)).Length); }
     finally { await session.ExecuteAsync(Command($"DROP SCHEMA IF EXISTS \"{schema}\" CASCADE"),default); }
 }

 [Fact] public async Task PhysicalQualityMaterializesFailuresAndExecutesHooksAsync(){var connection=Environment.GetEnvironmentVariable("DATABUILDRA_POSTGRES_TEST_CONNECTION")??throw new InvalidOperationException("DATABUILDRA_POSTGRES_TEST_CONNECTION is required for the physical PostgreSQL suite.");var schema="p2827quality_"+Guid.NewGuid().ToString("N")[..12];var adapter=new PostgreSqlAdapter(connection);await using var session=await adapter.OpenSessionAsync(default);try{await session.ExecuteAsync(Command($"CREATE SCHEMA \"{schema}\"; CREATE TABLE \"{schema}\".\"orders\" (id integer, state text); INSERT INTO \"{schema}\".\"orders\" VALUES (1,'ok'),(2,'bad')"),default);var model=new Model("orders","models/orders.sql",new Relation(schema,"orders"),Materialization.Table,"SELECT 1",[]);var rule=new DataTest("state","accepted_values",AcceptedValues:["ok"]);Assert.Equal(1,await adapter.CountFailuresAsync(model,rule,default));await adapter.StoreFailuresAsync(model,rule,default);Assert.Equal("bad",Convert.ToString(Assert.Single(await session.QueryAsync(Command("SELECT state FROM databuildra_quality.orders__accepted_values"),default)).Values["state"],System.Globalization.CultureInfo.InvariantCulture));await adapter.ExecuteHookAsync($"CREATE TABLE \"{schema}\".\"hook_events\" (id integer); INSERT INTO \"{schema}\".\"hook_events\" VALUES (1)",default);Assert.Single(await session.QueryAsync(Command($"SELECT id FROM \"{schema}\".\"hook_events\""),default));}finally{await session.ExecuteAsync(Command($"DROP SCHEMA IF EXISTS \"{schema}\" CASCADE; DROP SCHEMA IF EXISTS databuildra_quality CASCADE"),default);}}

 private static AdapterCommand Command(string sql)=>new(sql,ImmutableArray<AdapterParameter>.Empty);
 private static CompiledModel Incremental(string schema,string sql,IncrementalStrategy strategy,IReadOnlyList<string> keys,bool fullRefresh=false){var model=new Model("orders","models/orders.sql",new Relation(schema,"orders"),Materialization.Incremental,sql,[],new IncrementalConfig(keys,strategy,fullRefresh));return new CompiledModel(model,sql,[]);}
}
