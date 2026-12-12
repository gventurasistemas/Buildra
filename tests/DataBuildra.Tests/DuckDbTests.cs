using DataBuildra.Adapters.DuckDb;
using DataBuildra.Adapters.Abstractions;
using Xunit;
namespace DataBuildra.Tests;
public sealed class DuckDbTests { [Fact] public void DialectAndPlansAreLocalAndSingleWriter(){var adapter=new DuckDbAdapter();Assert.Equal(1,DuckDbAdapter.MaxParallelism);Assert.Equal("\"main\".\"orders\"",adapter.Dialect.RenderRelation(new AdapterRelation("main","orders")));Assert.Contains("CREATE OR REPLACE TABLE",DuckDbAdapter.RenderTable("orders","SELECT 1"));Assert.Contains("DELETE FROM",DuckDbAdapter.RenderSeed("orders"));Assert.Contains("BEGIN TRANSACTION",DuckDbAdapter.RenderSnapshot("history"));} }
