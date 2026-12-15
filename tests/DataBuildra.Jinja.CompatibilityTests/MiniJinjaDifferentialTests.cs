using System.Diagnostics;
using DataBuildra.Jinja;
using Xunit;

namespace DataBuildra.Jinja.CompatibilityTests;

public sealed class MiniJinjaDifferentialTests
{
    [Theory]
    [InlineData("plain text", "plain text")]
    [InlineData("{{ 1 + 2 }}", "3")]
    [InlineData("{% for item in '12' %}{{ item }}{% else %}empty{% endfor %}", "12")]
    [InlineData("{% macro greet(name, punctuation='!') %}Hello {{ name }}{{ punctuation }}{% endmacro %}{{ greet('Ada') }}", "Hello Ada!")]
    [InlineData("{{ ' Hello ' | trim | lower | upper }}", "HELLO")]
    public async Task ConfiguredMiniJinjaMatchesNativeOutputForSupportedFeatureAsync(string template, string expected)
    {
        var reference = await RenderReferenceAsync(template);

        var native = await RenderNativeAsync(template);

        Assert.True(reference.ExitCode == 0, reference.StandardError);
        Assert.True(native.Success, string.Join(Environment.NewLine, native.Diagnostics.Select(diagnostic => diagnostic.Message)));
        Assert.Equal(expected, reference.StandardOutput);
        Assert.Equal(reference.StandardOutput, native.Output);
    }

    [Fact]
    public async Task ConfiguredMiniJinjaAndNativeRejectStrictUndefinedNamesAsync()
    {
        var reference = await RenderReferenceAsync("{{ missing }}", strict: true);

        var native = await RenderNativeAsync("{{ missing }}");

        Assert.NotEqual(0, reference.ExitCode);
        Assert.False(native.Success);
        Assert.Contains(native.Diagnostics, diagnostic => diagnostic.Code == "JINJA4001");
    }

    private static async Task<JinjaVmResult> RenderNativeAsync(string template)
    {
        var parsed = JinjaParser.Parse(new JinjaTemplateSource("differential", template));
        Assert.Empty(parsed.Diagnostics);
        return await JinjaVirtualMachine.ExecuteAsync(JinjaBytecodeCompiler.Compile(parsed.Template));
    }

    private static async Task<ReferenceResult> RenderReferenceAsync(string template, bool strict = false)
    {
        var executable = Environment.GetEnvironmentVariable("DATABUILDRA_MINIJINJA_REFERENCE_EXECUTABLE");
        if (string.IsNullOrWhiteSpace(executable)) throw new InvalidOperationException("DATABUILDRA_MINIJINJA_REFERENCE_EXECUTABLE is required for differential tests.");
        var start = new ProcessStartInfo(executable)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        start.ArgumentList.Add("--template");
        start.ArgumentList.Add(template);
        start.ArgumentList.Add("--no-newline");
        if (strict) start.ArgumentList.Add("--strict");
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Unable to start configured MiniJinja reference executable.");
        var output = await process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        var error = await process.StandardError.ReadToEndAsync(CancellationToken.None);
        await process.WaitForExitAsync(CancellationToken.None);
        return new ReferenceResult(process.ExitCode, output, error);
    }

    private sealed record ReferenceResult(int ExitCode, string StandardOutput, string StandardError);
}
