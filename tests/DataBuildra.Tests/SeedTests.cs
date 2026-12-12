using DataBuildra.Core;
using Xunit;
namespace DataBuildra.Tests;
public sealed class SeedTests
{
 [Fact] public async Task CsvFixtureHasStableHashAndDoesNotDuplicateOnRepeat()
 { var root=Directory.CreateTempSubdirectory("dbr-seed-"); try { var file=Path.Combine(root.FullName,"orders.csv"); await File.WriteAllTextAsync(file,"id,name\n1,\"Ada, A.\"\n2,Bob\n"); var first=await SeedCsv.ReadAsync(root.FullName,file,default); var second=await SeedCsv.ReadAsync(root.FullName,file,default); Assert.Equal(["id","name"],first.Headers); Assert.Equal(2,first.Rows.Count); Assert.Equal(first.Sha256,second.Sha256); Assert.Equal(first.Rows,second.Rows); } finally { root.Delete(true); } }
 [Fact] public async Task RejectsOutsideWorkspaceAndMalformedRows()
 { var root=Directory.CreateTempSubdirectory("dbr-seed-"); try { var file=Path.Combine(root.FullName,"bad.csv"); await File.WriteAllTextAsync(file,"id,name\n1\n"); await Assert.ThrowsAsync<BuildException>(()=>SeedCsv.ReadAsync(root.FullName,file,default)); await Assert.ThrowsAsync<BuildException>(()=>SeedCsv.ReadAsync(root.FullName,Path.Combine(Path.GetTempPath(),"outside.csv"),default)); } finally { root.Delete(true); } }
}
