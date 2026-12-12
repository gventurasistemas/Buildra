using DataBuildra.Jinja;
using System.Diagnostics;
using Xunit;

namespace DataBuildra.Jinja.CompatibilityTests;

public sealed class JinjaContractCompatibilityTests
{
    [Fact]
    public void GenericContractDoesNotExposeDbtOrSqlCapabilities()
    {
        var publicAssemblyNames = typeof(JinjaEnvironment).Assembly
            .GetReferencedAssemblies()
            .Select(assembly => assembly.Name ?? string.Empty);

        Assert.DoesNotContain(publicAssemblyNames, name => name.Contains("dbt", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(publicAssemblyNames, name => name.Contains("Sql", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ConfiguredDbtReferenceAgreesThatCommentsAreLexicallyInvisibleAsync()
    {
        var executable = Environment.GetEnvironmentVariable("DATABUILDRA_DBT_REFERENCE_EXECUTABLE");
        var fixture = Environment.GetEnvironmentVariable("DATABUILDRA_DBT_REFERENCE_FIXTURE");
        if (string.IsNullOrWhiteSpace(executable) || string.IsNullOrWhiteSpace(fixture))
        {
            Assert.True(string.IsNullOrWhiteSpace(executable) && string.IsNullOrWhiteSpace(fixture), "The dbt reference executable and fixture must be configured together.");
            return;
        }

        const string template = "select 1 {# ignored lexical comment #} as id";
        var lexicalProjection = string.Concat(JinjaLexer.Tokenize(new JinjaTemplateSource("whitespace_comment.sql", template)).Tokens
            .Where(token => token.Kind == JinjaTokenKind.Text)
            .Select(token => token.Lexeme));
        var target = Path.Combine(fixture, "target-p28-05");
        var startInfo = new ProcessStartInfo(executable)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        startInfo.ArgumentList.Add("compile");
        startInfo.ArgumentList.Add("--project-dir");
        startInfo.ArgumentList.Add(fixture);
        startInfo.ArgumentList.Add("--profiles-dir");
        startInfo.ArgumentList.Add(fixture);
        startInfo.ArgumentList.Add("--target");
        startInfo.ArgumentList.Add(Environment.GetEnvironmentVariable("DATABUILDRA_DBT_REFERENCE_TARGET") ?? "dev");
        startInfo.ArgumentList.Add("--target-path");
        startInfo.ArgumentList.Add(target);
        startInfo.ArgumentList.Add("--no-send-anonymous-usage-stats");
        startInfo.ArgumentList.Add("--log-level");
        startInfo.ArgumentList.Add("error");
        startInfo.ArgumentList.Add("--select");
        startInfo.ArgumentList.Add("whitespace_comment");

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Unable to start the configured dbt executable.");
        var standardError = await process.StandardError.ReadToEndAsync(CancellationToken.None);
        await process.WaitForExitAsync(CancellationToken.None);
        Assert.True(process.ExitCode == 0, standardError);

        var compiledPath = Path.Combine(target, "compiled", "dbt_v2_0_11_minimal", "models", "whitespace_comment.sql");
        var referenceSql = await File.ReadAllTextAsync(compiledPath, CancellationToken.None);
        Assert.Equal(Normalize(referenceSql), Normalize(lexicalProjection));
    }

    [Fact]
    public async Task ConfiguredDbtReferenceAgreesOnSelectedValueSemanticsAsync()
    {
        var executable = Environment.GetEnvironmentVariable("DATABUILDRA_DBT_REFERENCE_EXECUTABLE");
        var fixture = Environment.GetEnvironmentVariable("DATABUILDRA_DBT_REFERENCE_FIXTURE");
        if (string.IsNullOrWhiteSpace(executable) || string.IsNullOrWhiteSpace(fixture)) return;
        var target = Path.Combine(fixture, "target-p28-07");
        var startInfo = new ProcessStartInfo(executable) { RedirectStandardError = true, UseShellExecute = false };
        foreach (var argument in new[] { "compile", "--project-dir", fixture, "--profiles-dir", fixture, "--target", Environment.GetEnvironmentVariable("DATABUILDRA_DBT_REFERENCE_TARGET") ?? "dev", "--target-path", target, "--no-send-anonymous-usage-stats", "--log-level", "error", "--select", "value_semantics" }) startInfo.ArgumentList.Add(argument);
        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Unable to start the configured dbt executable.");
        var error = await process.StandardError.ReadToEndAsync(CancellationToken.None);
        await process.WaitForExitAsync(CancellationToken.None);
        Assert.True(process.ExitCode == 0, error);
        var reference = await File.ReadAllTextAsync(Path.Combine(target, "compiled", "dbt_v2_0_11_minimal", "models", "value_semantics.sql"), CancellationToken.None);
        var native = $"select {JinjaValue.ToDisplayString(JinjaValue.Add(JinjaValue.From(1L), JinjaValue.From(2L)))} as whole_value, {JinjaValue.ToDisplayString(JinjaValue.From(JinjaValue.From(2L).ValueEquals(JinjaValue.From(2L))))} as equality_value";
        Assert.Equal(Normalize(reference), Normalize(native));
    }

    [Fact]
    public async Task ConfiguredDbtReferenceAgreesOnLoopAndShortCircuitFlowAsync()
    {
        var executable = Environment.GetEnvironmentVariable("DATABUILDRA_DBT_REFERENCE_EXECUTABLE");
        var fixture = Environment.GetEnvironmentVariable("DATABUILDRA_DBT_REFERENCE_FIXTURE");
        if (string.IsNullOrWhiteSpace(executable) || string.IsNullOrWhiteSpace(fixture)) return;
        var target = Path.Combine(fixture, "target-p28-10");
        var info = new ProcessStartInfo(executable) { RedirectStandardError = true, UseShellExecute = false };
        foreach (var argument in new[] { "compile", "--project-dir", fixture, "--profiles-dir", fixture, "--target", Environment.GetEnvironmentVariable("DATABUILDRA_DBT_REFERENCE_TARGET") ?? "dev", "--target-path", target, "--no-send-anonymous-usage-stats", "--log-level", "error", "--select", "flow_semantics" }) info.ArgumentList.Add(argument);
        using var process = Process.Start(info) ?? throw new InvalidOperationException("Unable to start the configured dbt executable.");
        var error = await process.StandardError.ReadToEndAsync(CancellationToken.None); await process.WaitForExitAsync(CancellationToken.None); Assert.True(process.ExitCode == 0, error);
        var reference = await File.ReadAllTextAsync(Path.Combine(target, "compiled", "dbt_v2_0_11_minimal", "models", "flow_semantics.sql"), CancellationToken.None);
        var nativeTemplate = "select '{% for item in '12' %}{{ item }}{% else %}empty{% endfor %}:{{ false and missing }}:{{ true or missing }}' as flow_value";
        var native = await JinjaVirtualMachine.ExecuteAsync(JinjaBytecodeCompiler.Compile(JinjaParser.Parse(new JinjaTemplateSource("flow_semantics.sql", nativeTemplate)).Template));
        Assert.Empty(native.Diagnostics);
        Assert.Equal(Normalize(reference), Normalize(native.Output));
    }

    [Fact]
    public async Task ConfiguredDbtReferenceAgreesOnFiltersAndFunctionAsync()
    {
        var executable = Environment.GetEnvironmentVariable("DATABUILDRA_DBT_REFERENCE_EXECUTABLE");
        var fixture = Environment.GetEnvironmentVariable("DATABUILDRA_DBT_REFERENCE_FIXTURE");
        if (string.IsNullOrWhiteSpace(executable) || string.IsNullOrWhiteSpace(fixture)) return;

        var target = Path.Combine(fixture, "target-p28-11");
        var info = new ProcessStartInfo(executable) { RedirectStandardError = true, UseShellExecute = false };
        foreach (var argument in new[] { "compile", "--project-dir", fixture, "--profiles-dir", fixture, "--target", Environment.GetEnvironmentVariable("DATABUILDRA_DBT_REFERENCE_TARGET") ?? "dev", "--target-path", target, "--no-send-anonymous-usage-stats", "--log-level", "error", "--select", "filter_semantics" }) info.ArgumentList.Add(argument);
        using var process = Process.Start(info) ?? throw new InvalidOperationException("Unable to start the configured dbt executable.");
        var error = await process.StandardError.ReadToEndAsync(CancellationToken.None); await process.WaitForExitAsync(CancellationToken.None); Assert.True(process.ExitCode == 0, error);
        var reference = await File.ReadAllTextAsync(Path.Combine(target, "compiled", "dbt_v2_0_11_minimal", "models", "filter_semantics.sql"), CancellationToken.None);
        const string nativeTemplate = "select '{{ ' Hello ' | trim | lower | upper }}:{{ range(3) | join('-') }}' as filter_value";
        var native = await JinjaVirtualMachine.ExecuteAsync(JinjaBytecodeCompiler.Compile(JinjaParser.Parse(new JinjaTemplateSource("filter_semantics.sql", nativeTemplate)).Template));
        Assert.Empty(native.Diagnostics);
        Assert.Equal(Normalize(reference), Normalize(native.Output));
    }

    [Fact]
    public async Task ConfiguredDbtReferenceAgreesOnMacroArgumentsAndDefaultsAsync()
    {
        var executable = Environment.GetEnvironmentVariable("DATABUILDRA_DBT_REFERENCE_EXECUTABLE");
        var fixture = Environment.GetEnvironmentVariable("DATABUILDRA_DBT_REFERENCE_FIXTURE");
        if (string.IsNullOrWhiteSpace(executable) || string.IsNullOrWhiteSpace(fixture)) return;

        var target = Path.Combine(fixture, "target-p28-12");
        var info = new ProcessStartInfo(executable) { RedirectStandardError = true, UseShellExecute = false };
        foreach (var argument in new[] { "compile", "--project-dir", fixture, "--profiles-dir", fixture, "--target", Environment.GetEnvironmentVariable("DATABUILDRA_DBT_REFERENCE_TARGET") ?? "dev", "--target-path", target, "--no-send-anonymous-usage-stats", "--log-level", "error", "--select", "macro_semantics" }) info.ArgumentList.Add(argument);
        using var process = Process.Start(info) ?? throw new InvalidOperationException("Unable to start the configured dbt executable.");
        var error = await process.StandardError.ReadToEndAsync(CancellationToken.None); await process.WaitForExitAsync(CancellationToken.None); Assert.True(process.ExitCode == 0, error);
        var reference = await File.ReadAllTextAsync(Path.Combine(target, "compiled", "dbt_v2_0_11_minimal", "models", "macro_semantics.sql"), CancellationToken.None);
        const string nativeTemplate = "{% macro greet(name, punctuation='!') %}Hello {{ name }}{{ punctuation }}{% endmacro %}\n{% macro panel() %}<{{ caller() }}>{% endmacro %}\nselect '{{ greet('Ada') }}|{{ greet(name='Lin', punctuation='?') }}|{% call panel() %}content{% endcall %}' as macro_value";
        var native = await JinjaVirtualMachine.ExecuteAsync(JinjaBytecodeCompiler.Compile(JinjaParser.Parse(new JinjaTemplateSource("macro_semantics.sql", nativeTemplate)).Template));
        Assert.Empty(native.Diagnostics);
        Assert.Equal(Normalize(reference), Normalize(native.Output));
    }

    [Fact]
    public async Task ConfiguredDbtReferenceAgreesOnMacroScopeAndFiniteRecursionAsync()
    {
        var executable = Environment.GetEnvironmentVariable("DATABUILDRA_DBT_REFERENCE_EXECUTABLE"); var fixture = Environment.GetEnvironmentVariable("DATABUILDRA_DBT_REFERENCE_FIXTURE");
        if (string.IsNullOrWhiteSpace(executable) || string.IsNullOrWhiteSpace(fixture)) return;
        var target = Path.Combine(fixture, "target-p28-12-scope"); var info = new ProcessStartInfo(executable) { RedirectStandardError = true, UseShellExecute = false };
        foreach (var argument in new[] { "compile", "--project-dir", fixture, "--profiles-dir", fixture, "--target", Environment.GetEnvironmentVariable("DATABUILDRA_DBT_REFERENCE_TARGET") ?? "dev", "--target-path", target, "--no-send-anonymous-usage-stats", "--log-level", "error", "--select", "macro_scope", "macro_recursion" }) info.ArgumentList.Add(argument);
        using var process = Process.Start(info) ?? throw new InvalidOperationException("Unable to start the configured dbt executable."); var error = await process.StandardError.ReadToEndAsync(CancellationToken.None); await process.WaitForExitAsync(CancellationToken.None); Assert.True(process.ExitCode == 0, error);
        const string scopeTemplate = "{% set value = 'outer' %}{% macro change(value) %}{% set value = 'inner' %}{{ value }}{% endmacro %}\nselect '{{ change('arg') }}:{{ value }}' as scope_value";
        const string recursionTemplate = "{% macro countdown(value) %}{% if value == 0 %}end{% else %}{{ countdown(value - 1) }}{% endif %}{% endmacro %}\nselect '{{ countdown(3) }}' as recursion_value";
        var scope = await JinjaVirtualMachine.ExecuteAsync(JinjaBytecodeCompiler.Compile(JinjaParser.Parse(new JinjaTemplateSource("macro_scope.sql", scopeTemplate)).Template));
        var recursion = await JinjaVirtualMachine.ExecuteAsync(JinjaBytecodeCompiler.Compile(JinjaParser.Parse(new JinjaTemplateSource("macro_recursion.sql", recursionTemplate)).Template));
        Assert.Empty(scope.Diagnostics); Assert.Empty(recursion.Diagnostics);
        var compiled = Path.Combine(target, "compiled", "dbt_v2_0_11_minimal", "models");
        Assert.Equal(Normalize(await File.ReadAllTextAsync(Path.Combine(compiled, "macro_scope.sql"), CancellationToken.None)), Normalize(scope.Output));
        Assert.Equal(Normalize(await File.ReadAllTextAsync(Path.Combine(compiled, "macro_recursion.sql"), CancellationToken.None)), Normalize(recursion.Output));
    }

    [Fact]
    public async Task ConfiguredDbtReferenceAndNativeBothTreatUnknownMacroArgumentsAsUndefinedAsync()
    {
        var executable = Environment.GetEnvironmentVariable("DATABUILDRA_DBT_REFERENCE_EXECUTABLE"); var fixture = Environment.GetEnvironmentVariable("DATABUILDRA_DBT_REFERENCE_FIXTURE");
        if (string.IsNullOrWhiteSpace(executable) || string.IsNullOrWhiteSpace(fixture)) return;
        var target = Path.Combine(fixture, "target-p28-12-invalid"); var info = new ProcessStartInfo(executable) { RedirectStandardError = true, UseShellExecute = false };
        foreach (var argument in new[] { "compile", "--project-dir", fixture, "--profiles-dir", fixture, "--target", Environment.GetEnvironmentVariable("DATABUILDRA_DBT_REFERENCE_TARGET") ?? "dev", "--target-path", target, "--no-send-anonymous-usage-stats", "--log-level", "error", "--select", "macro_invalid" }) info.ArgumentList.Add(argument);
        using var process = Process.Start(info) ?? throw new InvalidOperationException("Unable to start the configured dbt executable."); var error = await process.StandardError.ReadToEndAsync(CancellationToken.None); await process.WaitForExitAsync(CancellationToken.None); Assert.True(process.ExitCode == 0, error);
        const string nativeTemplate = "{% macro only(value) %}{{ value }}{% endmacro %}\nselect '{{ only(other='x') }}' as invalid_value";
        var native = await JinjaVirtualMachine.ExecuteAsync(JinjaBytecodeCompiler.Compile(JinjaParser.Parse(new JinjaTemplateSource("macro_invalid.sql", nativeTemplate)).Template));
        Assert.Empty(native.Diagnostics);
        var reference = await File.ReadAllTextAsync(Path.Combine(target, "compiled", "dbt_v2_0_11_minimal", "models", "macro_invalid.sql"), CancellationToken.None);
        Assert.Equal(Normalize(reference), Normalize(native.Output));
    }

    private static string Normalize(string value) => value.Replace("\r\n", "\n", StringComparison.Ordinal).Trim();
}
