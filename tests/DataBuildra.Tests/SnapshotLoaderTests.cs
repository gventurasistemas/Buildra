using DataBuildra.Loader;
using Xunit;
namespace DataBuildra.Tests;
public sealed class SnapshotLoaderTests
{
 [Fact] public void SnapshotYamlKeyIsAccepted()
 { var root=Directory.CreateTempSubdirectory("dbr-snapshot-"); try { File.WriteAllText(Path.Combine(root.FullName,"databuildra.yml"),"name: demo\nconfig_version: 1\nprofile: warehouse\nsnapshots:\n  customers: {unique_key: id, strategy: timestamp, updated_at: updated_at}\n"); Directory.CreateDirectory(Path.Combine(root.FullName,"models","m")); File.WriteAllText(Path.Combine(root.FullName,"models","m","x.sql"),"SELECT 1 AS id"); Assert.Equal("demo",ProjectLoader.Load(root.FullName).Name); } finally { root.Delete(true); } }
}
