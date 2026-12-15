using DataBuildra.Core;
using DataBuildra.Compiler;
using DataBuildra.Graph;
using DataBuildra.Engine;
using DataBuildra.Adapters.Abstractions;
using DataBuildra.Adapters.SqlServer;
using DataBuildra.Loader;
using Xunit;
namespace DataBuildra.Tests;
public sealed class EngineTests
{
    private static readonly string[] DiamondOrder = ["a", "b", "c", "d"];
    private static readonly string[] ExecutedIndependentNodes = ["a", "c"];
    static Model M(string name, string sql = "SELECT 1 AS id", params DataTest[] tests) => new(name,$"models/{name}.sql",new("analytics",name),Materialization.View,sql,tests);
    static Project P(params Model[] models) => new("demo",".","demo",models,new Dictionary<string,Relation>(StringComparer.OrdinalIgnoreCase) { ["raw.orders"] = new("raw","orders") });
    static IReadOnlyList<CompiledModel> C(params Model[] models) => ModelCompiler.Compile(P(models));
    [Fact] public void CompilesRefAndSource()
    {
        var result = C(M("mart","SELECT * FROM {{ ref('stage') }}"),M("stage","SELECT * FROM {{ source('raw', 'orders') }}"));
        Assert.Equal("SELECT * FROM [analytics].[stage]",result[0].Sql);
        Assert.Equal("stage",Assert.Single(result[0].Dependencies));
        Assert.Equal("SELECT * FROM [raw].[orders]",result[1].Sql);
    }
    [Fact] public void OrdersDiamond()
    {
        var result = DependencyGraph.Sort(C(M("d","SELECT * FROM {{ ref('b') }} UNION ALL SELECT * FROM {{ ref('c') }}"),M("c","SELECT * FROM {{ ref('a') }}"),M("b","SELECT * FROM {{ ref('a') }}"),M("a")));
        Assert.Equal(DiamondOrder,result.Select(x=>x.Model.Name));
    }
    [Fact] public void RejectsCycle() => Assert.Throws<BuildException>(() => DependencyGraph.Sort(C(M("a","SELECT * FROM {{ ref('b') }}"),M("b","SELECT * FROM {{ ref('a') }}"))));
    [Theory]
    [InlineData("SELECT * FROM {{ ref('missing') }}")]
    [InlineData("SELECT {{ unsupported('x') }}")]
    [InlineData("SELECT {{ ref('x')")]
    [InlineData("DELETE FROM X")]
    [InlineData("SELECT 1; SELECT 2")]
    public void RejectsUnsupportedSql(string sql) => Assert.ThrowsAny<BuildException>(() => C(M("x",sql)));
    [Fact] public void RejectsIdentifierInjection() => Assert.Throws<BuildException>(() => Identifier.Quote("x]; DROP TABLE y"));
    [Fact] public void RendersViewAndCreateOnlyTable()
    {
        var model = C(M("x"))[0];
        Assert.StartsWith("CREATE OR ALTER VIEW [analytics].[x] AS",SqlServerAdapter.RenderMaterialization(model));
        var table = model with { Model = model.Model with { Materialization = Materialization.Table } };
        Assert.Contains("SELECT * INTO [analytics].[x__dbr_",SqlServerAdapter.RenderMaterialization(table));
        Assert.DoesNotContain("DROP TABLE [analytics].[x];",SqlServerAdapter.RenderMaterialization(table));
    }
    [Fact] public async Task FailureSkipsOnlyDescendants()
    {
        var adapter = new FakeAdapter { Fail = "a" };
        var result = await new ExecutionEngine(adapter).RunAsync(C(M("a"),M("b","SELECT * FROM {{ ref('a') }}"),M("c")),true,false,default);
        Assert.Equal(NodeStatus.Failed,result.Single(x=>x.Name=="a").Status);
        Assert.Equal(NodeStatus.Skipped,result.Single(x=>x.Name=="b").Status);
        Assert.Equal(NodeStatus.Success,result.Single(x=>x.Name=="c").Status);
        Assert.Equal(ExecutedIndependentNodes,adapter.Executed);
    }
    [Fact] public async Task QualityFailureBlocksDownstream()
    {
        var adapter = new FakeAdapter { Violations = 1 };
        var result = await new ExecutionEngine(adapter).RunAsync(C(M("a","SELECT 1 AS id",new DataTest("id","not_null")),M("b","SELECT * FROM {{ ref('a') }}")),true,true,default);
        Assert.Equal(NodeStatus.Failed,result[0].Status);
        Assert.Equal(NodeStatus.Skipped,result[1].Status);
    }
    [Fact] public async Task HooksRunAroundSuccessfulMaterialization()
    { var adapter=new FakeAdapter();var model=M("a") with { PreHooks=["pre"], PostHooks=["post"]};var result=Assert.Single(await new ExecutionEngine(adapter).RunAsync(C(model),true,false,default));Assert.Equal(NodeStatus.Success,result.Status);Assert.Equal(["pre","a","post"],adapter.Executed); }
    [Fact] public async Task GlobalHooksRunOnceAroundThePlan()
    { var adapter=new FakeAdapter();var result=await new ExecutionEngine(adapter).RunAsync(C(M("a"),M("b")),new ExecutionOptions(true,false,onRunStart:["start"],onRunEnd:["end"]),default);Assert.All(result,node=>Assert.Equal(NodeStatus.Success,node.Status));Assert.Equal(["start","a","b","end"],adapter.Executed); }
    [Fact] public async Task PostHookDoesNotRunAfterQualityFailure()
    { var adapter=new FakeAdapter { Violations=1 };var model=M("a","SELECT 1 AS id",new DataTest("id","not_null")) with { PreHooks=["pre"], PostHooks=["post"]};var result=Assert.Single(await new ExecutionEngine(adapter).RunAsync(C(model),true,true,default));Assert.Equal(NodeStatus.Failed,result.Status);Assert.Equal(["pre","a"],adapter.Executed); }
    [Fact] public async Task BuildActionPlanBlocksOnlyDescendants()
    { var executed=new List<string>();var plan=new[]{new BuildActionNode("seed:orders",[],_=>throw new BuildException("seed failed")),new BuildActionNode("model:orders",["seed:orders"],_=>{executed.Add("model");return Task.CompletedTask;}),new BuildActionNode("snapshot:orders",[],_=>{executed.Add("snapshot");return Task.CompletedTask;})};var results=await BuildActionEngine.RunAsync(plan,2,false,default);Assert.Equal(NodeStatus.Failed,results.Single(result=>result.Name=="seed:orders").Status);Assert.Equal(NodeStatus.Skipped,results.Single(result=>result.Name=="model:orders").Status);Assert.Equal(NodeStatus.Success,results.Single(result=>result.Name=="snapshot:orders").Status);Assert.Equal(["snapshot"],executed); }
    [Fact] public async Task BuildActionTimeoutFailsAndBlocksDescendants()
    { var plan=new[]{new BuildActionNode("seed:orders",[],token=>Task.Delay(Timeout.InfiniteTimeSpan,token)),new BuildActionNode("model:orders",["seed:orders"],_=>Task.CompletedTask)};var results=await BuildActionEngine.RunAsync(plan,1,false,default,TimeSpan.FromMilliseconds(25));Assert.Equal(NodeStatus.Failed,results.Single(result=>result.Name=="seed:orders").Status);Assert.Equal(NodeStatus.Skipped,results.Single(result=>result.Name=="model:orders").Status); }
    [Fact] public async Task CancellationPreventsDispatch()
    {
        var adapter = new FakeAdapter(); using var cts = new CancellationTokenSource(); cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>new ExecutionEngine(adapter).RunAsync(C(M("a")),true,false,cts.Token));
        Assert.Empty(adapter.Executed);
    }
    [Fact] public void LoadsYamlAndModels()
    {
        var root = Directory.CreateTempSubdirectory("databuildra-test-");
        try
        {
            File.WriteAllText(Path.Combine(root.FullName,"databuildra.yml"),"name: demo\nconfig_version: 1\nprofile: demo\nmodels:\n  staging: {schema: stg, materialized: view}\n");
            var folder=root.CreateSubdirectory("models/staging"); File.WriteAllText(Path.Combine(folder.FullName,"stage.sql"),"SELECT 1 AS id");
            var model=Assert.Single(ProjectLoader.Load(root.FullName).Models);
            Assert.Equal("[stg].[stage]",model.Relation.Sql);
        }
        finally { root.Delete(true); }
    }
    private sealed class FakeAdapter : IDatabaseAdapter, IHookExecutor
    {
        public string? Fail {get;init;} public long Violations {get;init;} public List<string> Executed {get;} = [];
        public Task CheckConnectionAsync(CancellationToken ct) => Task.CompletedTask;
        public Task MaterializeAsync(CompiledModel model,CancellationToken ct) { Executed.Add(model.Model.Name); if(model.Model.Name==Fail) throw new BuildException("Fake failure"); return Task.CompletedTask; }
        public Task<long> CountFailuresAsync(Model model,DataTest test,CancellationToken ct) => Task.FromResult(Violations);
        public Task ExecuteHookAsync(string sql,CancellationToken ct) { Executed.Add(sql); return Task.CompletedTask; }
    }
}
