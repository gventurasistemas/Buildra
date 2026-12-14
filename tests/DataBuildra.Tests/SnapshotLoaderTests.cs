using DataBuildra.Loader;
using DataBuildra.Core;
using Xunit;
namespace DataBuildra.Tests;
public sealed class SnapshotLoaderTests
{
 [Fact] public void SnapshotYamlKeyIsAccepted()
 { var root=Directory.CreateTempSubdirectory("dbr-snapshot-"); try { File.WriteAllText(Path.Combine(root.FullName,"databuildra.yml"),"name: demo\nconfig_version: 1\nprofile: warehouse\nsnapshots:\n  customers: {unique_key: id, strategy: timestamp, updated_at: updated_at, source_sql: 'SELECT id, updated_at FROM raw.customers'}\n"); Directory.CreateDirectory(Path.Combine(root.FullName,"models","m")); File.WriteAllText(Path.Combine(root.FullName,"models","m","x.sql"),"SELECT 1 AS id"); var project=ProjectLoader.Load(root.FullName); Assert.Equal("demo",project.Name); Assert.Equal(SnapshotStrategy.Timestamp,project.SnapshotDefinitions!["customers"].Strategy); } finally { root.Delete(true); } }
}
