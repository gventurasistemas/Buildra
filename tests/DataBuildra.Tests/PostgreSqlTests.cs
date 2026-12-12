using DataBuildra.Adapters.PostgreSql;
using DataBuildra.Adapters.Abstractions;
using Xunit;
namespace DataBuildra.Tests;
public sealed class PostgreSqlTests { [Fact] public void DialectAndPlansUsePostgresQuotingAndTransactions(){var dialect=new PostgreSqlDialect();Assert.Equal("\"sales\".\"orders\"",dialect.RenderRelation(new AdapterRelation("sales","orders")));Assert.Contains("CREATE TABLE \"sales\".\"orders\"",PostgreSqlAdapter.RenderTable("sales","orders","SELECT 1"));Assert.Contains("TRUNCATE TABLE",PostgreSqlAdapter.RenderSeed("sales","orders",["id"]));Assert.Contains("BEGIN; UPDATE",PostgreSqlAdapter.RenderSnapshot("snap","history","SELECT id, checksum FROM raw","id","checksum"));} }
