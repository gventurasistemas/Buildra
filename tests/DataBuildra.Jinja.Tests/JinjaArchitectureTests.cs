using DataBuildra.Jinja;
using Xunit;

namespace DataBuildra.Jinja.Tests;

public sealed class JinjaArchitectureTests
{
    [Fact]
    public void DefaultEnvironmentHasSafeLimitsAndGenericSyntax()
    {
        var environment = JinjaEnvironment.Create();

        Assert.Equal("{{", environment.Options.Syntax.VariableStart);
        Assert.Equal("}}", environment.Options.Syntax.VariableEnd);
        Assert.True(environment.Options.Limits.MaxInstructions > 0);
        Assert.True(environment.Options.Limits.MaxOutputCharacters > 0);
        Assert.Empty(environment.Extensions);
    }

    [Fact]
    public void ExtensionsAreTypedImmutableAndRejectDuplicateNames()
    {
        var environment = JinjaEnvironment.Create()
            .WithExtension(new JinjaExtensionDescriptor("upper", JinjaExtensionKind.Filter));

        Assert.Single(environment.Extensions);
        Assert.Equal("upper", environment.Extensions[0].Name);
        Assert.Throws<ArgumentException>(() => environment.WithExtension(new JinjaExtensionDescriptor("upper", JinjaExtensionKind.Filter)));
    }

    [Fact]
    public void LimitsAndSyntaxRejectUnsafeOrAmbiguousConfiguration()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new JinjaExecutionLimits(maxInstructions: 0));
        Assert.Throws<ArgumentException>(() => new JinjaSyntax("{{", "{{", "{%", "%}", "{#", "#}"));
    }

    [Fact]
    public void DiagnosticsRetainAnIndependentSourceSpan()
    {
        var span = new JinjaSourceSpan("model.sql", offset: 8, line: 2, column: 3, length: 4);
        var diagnostic = new JinjaDiagnostic("JINJA0001", "Unexpected token.", JinjaDiagnosticSeverity.Error, span);

        Assert.Equal("JINJA0001", diagnostic.Code);
        Assert.Equal(2, diagnostic.Span!.Line);
    }
}
