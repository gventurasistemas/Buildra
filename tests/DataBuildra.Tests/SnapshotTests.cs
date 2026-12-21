using DataBuildra.Core;
using DataBuildra.Adapters.SqlServer;
using Xunit;
namespace DataBuildra.Tests;
public sealed class SnapshotTests
{
 [Fact] public void HistoryIsIdempotentAndCapturesChangesAndDeletes()
 { var t1=new DateTimeOffset(2026,1,1,0,0,0,TimeSpan.Zero); var first=SnapshotEngine.Apply([],new Dictionary<string,string>{{"1","a"}},t1); var same=SnapshotEngine.Apply(first,new Dictionary<string,string>{{"1","a"}},t1.AddMinutes(1)); var changed=SnapshotEngine.Apply(same,new Dictionary<string,string>{{"1","b"}},t1.AddHours(1)); var deleted=SnapshotEngine.Apply(changed,new Dictionary<string,string>(),t1.AddHours(2),SnapshotDeletePolicy.Tombstone); Assert.Single(same); Assert.Equal(2,changed.Count); Assert.Equal(3,deleted.Count); Assert.True(deleted[deleted.Count-1].IsDeleted); }
 [Fact] public void TimestampStrategyIsIdempotentAndRejectsNonUtcTime()
 { var now=new DateTimeOffset(2026,1,1,0,0,0,TimeSpan.Zero); var source=new Dictionary<string,DateTimeOffset>{{"1",now}}; var first=SnapshotEngine.ApplyTimestamp([],source,now); var same=SnapshotEngine.ApplyTimestamp(first,source,now.AddMinutes(1)); Assert.Single(same); Assert.Throws<BuildException>(()=>SnapshotEngine.ApplyTimestamp([],new Dictionary<string,DateTimeOffset>{{"1",now.ToOffset(TimeSpan.FromHours(1))}},now)); }
 [Fact] public void SqlPlanClosesThenInsertsInsideRollbackTransaction()
 { var sql=SqlServerSnapshot.Render("snap","history","SELECT id, checksum FROM raw", "id","checksum"); Assert.Contains("UPDATE [target]",sql); Assert.Contains("INSERT INTO [snap].[history]",sql); Assert.Contains("ROLLBACK TRANSACTION",sql); }
 [Fact] public void DeletePoliciesIgnoreOrInvalidateAsConfigured()
 { var t=new DateTimeOffset(2026,1,1,0,0,0,TimeSpan.Zero); var history=SnapshotEngine.Apply([],new Dictionary<string,string>{{"1","a"}},t); var empty=new Dictionary<string,string>(); var ignored=SnapshotEngine.Apply(history,empty,t.AddHours(1),SnapshotDeletePolicy.Ignore); var invalidated=SnapshotEngine.Apply(history,empty,t.AddHours(1),SnapshotDeletePolicy.Invalidate); Assert.Null(Assert.Single(ignored).ValidToUtc); Assert.Equal(t.AddHours(1),Assert.Single(invalidated).ValidToUtc); }
 [Fact] public void LateTimestampDoesNotChangeCurrentVersion()
 { var t=new DateTimeOffset(2026,1,2,0,0,0,TimeSpan.Zero); var history=SnapshotEngine.ApplyTimestamp([],new Dictionary<string,DateTimeOffset>{{"1",t}},t); var late=SnapshotEngine.ApplyTimestamp(history,new Dictionary<string,DateTimeOffset>{{"1",t.AddDays(-1)}},t.AddHours(1)); Assert.Single(late); Assert.Null(late[0].ValidToUtc); }
 [Fact] public void EqualTimestampCreatesAReplacementWithVersionKey()
 { var t=new DateTimeOffset(2026,1,2,0,0,0,TimeSpan.Zero); var first=SnapshotEngine.Apply([],new Dictionary<string,string>{{"1","a"}},t); var changed=SnapshotEngine.Apply(first,new Dictionary<string,string>{{"1","b"}},t); Assert.Equal(2,changed.Count); Assert.Equal(t,changed[0].ValidToUtc); Assert.NotNull(changed[1].VersionKey); Assert.NotEqual(changed[0].VersionKey,changed[1].VersionKey); }
 [Fact] public void DuplicateActiveHistoryIsRejected()
 { var t=new DateTimeOffset(2026,1,2,0,0,0,TimeSpan.Zero); var history=new[]{new SnapshotRow("1","a",t,null),new SnapshotRow("1","b",t,null)}; Assert.Throws<BuildException>(()=>SnapshotEngine.Apply(history,new Dictionary<string,string>{{"1","a"}},t)); }
}
