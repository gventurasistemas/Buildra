using DataBuildra.Artifacts;
using DataBuildra.Compiler;
using DataBuildra.Core;
using Xunit;
namespace DataBuildra.Tests;
public sealed class DocumentationTests
{
 [Fact] public void LineageAndHtmlAreCorrectAndSanitized()
 { var a=new Model("a","models/a.sql",new Relation("analytics","a"),Materialization.View,"SELECT 1",[]); var b=new Model("b","models/b.sql",new Relation("analytics","b"),Materialization.View,"SELECT * FROM {{ ref('a') }}",[]); var project=new Project("demo<script>",".","dev",[a,b],new Dictionary<string,Relation>()); var plan=ModelCompiler.Compile(project); var lineage=ArtifactBuilder.Lineage(project,plan).Json; var html=ArtifactBuilder.Documentation(project,plan).Json; Assert.Contains("\"from\": \"a\"",lineage); Assert.Contains("&lt;script&gt;",html); Assert.DoesNotContain("<script>",html); }
}
