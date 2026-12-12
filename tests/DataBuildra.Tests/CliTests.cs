using System.Diagnostics;
using Xunit;

namespace DataBuildra.Tests;

public sealed class CliTests
{
    [Fact]
    public async Task InitThenParseAndSelectWorkWithoutDatabaseAccess()
    {
        var parent = Directory.CreateTempSubdirectory("databuildra-cli-");
        var project = Path.Combine(parent.FullName, "sample");
        try
        {
            var init = await RunAsync("init", project);
            var parse = await RunAsync("parse", "--project-dir", project, "--log-format", "json");
            var list = await RunAsync("list", "--project-dir", project, "--select", "example");
            Assert.Equal(0, init.ExitCode);
            Assert.Equal(0, parse.ExitCode);
            Assert.Equal(0, list.ExitCode);
            Assert.Contains("example", list.StandardOutput, StringComparison.Ordinal);
        }
        finally { parent.Delete(true); }
    }

    [Fact]
    public async Task InvalidArgumentsReturnUsageExitCode()
    {
        var result = await RunAsync("run", "--project-dir", "examples/sales");
        Assert.Equal(2, result.ExitCode);
        Assert.Contains("--apply", result.StandardError, StringComparison.Ordinal);
    }

    private static async Task<ProcessResult> RunAsync(params string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "DataBuildra.Cli.dll"));
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Unable to start CLI.");
        var output = await process.StandardOutput.ReadToEndAsync();
        var error = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        return new ProcessResult(process.ExitCode, output, error);
    }

    private sealed record ProcessResult(int ExitCode, string StandardOutput, string StandardError);
}
