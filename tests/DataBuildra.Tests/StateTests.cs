using System.Collections.Immutable;
using DataBuildra.Core;
using DataBuildra.State;
using Xunit;
namespace DataBuildra.Tests;
public sealed class StateTests
{
 [Fact] public async Task SqliteStatePersistsAndReplacesSnapshot()
 { var root=Directory.CreateTempSubdirectory("dbr-state-"); try { var store=new SqliteStateStore(Path.Combine(root.FullName,"state.db")); var id=new NodeId("demo",NodeKind.Model,"orders"); var first=new StateSnapshot("v1",[id],ImmutableDictionary<string,string>.Empty.Add(id.Value,"a")); await store.WriteAsync(first,default); Assert.Equal("a",(await store.ReadAsync("v1",default))!.Hashes![id.Value]); await store.WriteAsync(first with { Hashes=first.Hashes!.SetItem(id.Value,"b") },default); Assert.Equal("b",(await store.ReadAsync("v1",default))!.Hashes![id.Value]); } finally { root.Delete(true); } }
 [Fact] public void FingerprintInvalidatesTransitivelyAndRetryTracksDescendants()
 { var a=new CompiledNode(new NodeId("demo",NodeKind.Model,"a"),"SELECT 1",[]); var b=new CompiledNode(new NodeId("demo",NodeKind.Model,"b"),"SELECT 2",[a.Id]); var before=StatePlanner.Fingerprints([a,b],"sqlserver","1"); var changed=new CompiledNode(a.Id,"SELECT 3",[]); var after=StatePlanner.Fingerprints([changed,b],"sqlserver","1"); var snapshot=new StateSnapshot("v1",[a.Id,b.Id],before); Assert.Equal([a.Id.Value,b.Id.Value],StatePlanner.Modified(snapshot,after,[a.Id,b.Id]).Select(id=>id.Value).ToArray()); Assert.Equal(["a","b"],StatePlanner.Retryable([new NodeResult("a",NodeStatus.Failed,0)],new Dictionary<string,IReadOnlyList<string>>{{"a",["b"]}}).ToArray()); }
}
