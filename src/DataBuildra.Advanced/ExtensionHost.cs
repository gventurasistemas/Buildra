using System.Collections.Immutable;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DataBuildra.Core;

namespace DataBuildra.Advanced;

public sealed record ExtensionDefinition(
    string Name,
    Version ContractVersion,
    string ExecutablePath,
    IReadOnlyList<string> Arguments,
    string WorkingDirectory,
    TimeSpan Timeout,
    int MaximumOutputBytes,
    IReadOnlyList<string> EnvironmentAllowlist)
{
    public string Name { get; } = Identifier.Require(Name);
    public Version ContractVersion { get; } = ContractVersion ?? throw new ArgumentNullException(nameof(ContractVersion));
}

public sealed record ExtensionRequest(string Operation, ImmutableDictionary<string, TypedValue> Parameters, IReadOnlyList<NodeId> Dependencies)
{
    public string Operation { get; } = Identifier.Require(Operation);
}

public sealed record ExtensionResponse(bool Success, int ProcessId, ImmutableDictionary<string, JsonElement> Outputs, string? Error);

public sealed class ExtensionExecutionPolicy
{
    private ExtensionExecutionPolicy(bool enabled, ImmutableDictionary<string, string> executableHashes, string rootDirectory, ImmutableDictionary<string, string> environment)
    {
        Enabled = enabled;
        ExecutableHashes = executableHashes;
        RootDirectory = rootDirectory;
        Environment = environment;
    }

    public bool Enabled { get; }
    public ImmutableDictionary<string, string> ExecutableHashes { get; }
    public string RootDirectory { get; }
    public ImmutableDictionary<string, string> Environment { get; }

    public static ExtensionExecutionPolicy Create(bool enabled, IEnumerable<(string Path, string Sha256)> executables, string rootDirectory, IReadOnlyDictionary<string, string> environment)
    {
        ArgumentNullException.ThrowIfNull(executables);
        ArgumentNullException.ThrowIfNull(environment);
        var root = CanonicalDirectory(rootDirectory);
        var hashes = executables.ToImmutableDictionary(
            item => CanonicalFile(item.Path),
            item => item.Sha256.ToLowerInvariant(),
            StringComparer.OrdinalIgnoreCase);
        return new ExtensionExecutionPolicy(enabled, hashes, root, environment.ToImmutableDictionary(StringComparer.Ordinal));
    }

    internal bool IsUnderRoot(string path) => path.StartsWith(RootDirectory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || string.Equals(path, RootDirectory, StringComparison.OrdinalIgnoreCase);
    internal static string CanonicalFile(string path) => Path.GetFullPath(path);
    internal static string CanonicalDirectory(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
}

public static class ExtensionProcessRunner
{
    public static async Task<ExtensionResponse> RunAsync(ExtensionDefinition definition, ExtensionRequest request, ExtensionExecutionPolicy policy, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(policy);
        if (!policy.Enabled) throw new BuildException("Extension execution is disabled by policy.");
        if (definition.ContractVersion.Major != AdvancedContract.Version.Major) throw new BuildException("Extension contract major version is incompatible.");
        if (definition.Timeout <= TimeSpan.Zero || definition.MaximumOutputBytes <= 0) throw new BuildException("Extension limits must be positive.");

        var executable = ExtensionExecutionPolicy.CanonicalFile(definition.ExecutablePath);
        var workingDirectory = ExtensionExecutionPolicy.CanonicalDirectory(definition.WorkingDirectory);
        if (!policy.ExecutableHashes.TryGetValue(executable, out var expectedHash) || !string.Equals(expectedHash, Sha256(executable), StringComparison.OrdinalIgnoreCase))
            throw new BuildException("Extension executable is not approved by hash.");
        if (!policy.IsUnderRoot(workingDirectory) || definition.Arguments.Any(argument => !policy.IsUnderRoot(ExtensionExecutionPolicy.CanonicalFile(argument))))
            throw new BuildException("Extension paths must remain under the approved root.");

        var start = new ProcessStartInfo(executable)
        {
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        foreach (var argument in definition.Arguments) start.ArgumentList.Add(argument);
        start.Environment.Clear();
        foreach (var name in definition.EnvironmentAllowlist.Distinct(StringComparer.Ordinal))
        {
            if (policy.Environment.TryGetValue(name, out var value)) start.Environment[name] = value;
        }

        using var process = new Process { StartInfo = start };
        if (!process.Start()) throw new BuildException("Extension process did not start.");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(definition.Timeout);
        try
        {
            var payload = new { operation = request.Operation, parameters = request.Parameters.ToDictionary(pair => pair.Key, pair => new { kind = pair.Value.Kind.ToString(), value = pair.Value.Value }) };
            await JsonSerializer.SerializeAsync(process.StandardInput.BaseStream, payload, cancellationToken: timeout.Token);
            await process.StandardInput.FlushAsync(timeout.Token);
            process.StandardInput.Close();
            var outputTask = ReadBoundedAsync(process.StandardOutput, definition.MaximumOutputBytes, timeout.Token);
            var errorTask = ReadBoundedAsync(process.StandardError, definition.MaximumOutputBytes, timeout.Token);
            var exitTask = process.WaitForExitAsync(timeout.Token);
            var pending = new List<Task> { outputTask, errorTask, exitTask };
            while (pending.Count > 0)
            {
                var completed = await Task.WhenAny(pending);
                await completed;
                pending.Remove(completed);
            }
            var output = await outputTask;
            var error = await errorTask;
            if (process.ExitCode != 0) return new ExtensionResponse(false, process.Id, ImmutableDictionary<string, JsonElement>.Empty, string.IsNullOrWhiteSpace(error) ? "Extension process failed." : error);
            using var response = JsonDocument.Parse(output);
            var root = response.RootElement;
            var outputs = root.TryGetProperty("outputs", out var outputElement) && outputElement.ValueKind == JsonValueKind.Object
                ? outputElement.EnumerateObject().ToImmutableDictionary(property => property.Name, property => property.Value.Clone(), StringComparer.Ordinal)
                : ImmutableDictionary<string, JsonElement>.Empty;
            var success = root.TryGetProperty("success", out var successElement) && successElement.ValueKind == JsonValueKind.True;
            var reportedProcessId = root.TryGetProperty("processId", out var processIdElement) && processIdElement.TryGetInt32(out var value) ? value : process.Id;
            var reportedError = root.TryGetProperty("error", out var errorElement) && errorElement.ValueKind == JsonValueKind.String ? errorElement.GetString() : null;
            return new ExtensionResponse(success, reportedProcessId, outputs, reportedError);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
            throw new TimeoutException($"Extension '{definition.Name}' timed out.");
        }
        finally
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
        }
    }

    private static async Task<string> ReadBoundedAsync(StreamReader reader, int maximumBytes, CancellationToken cancellationToken)
    {
        var buffer = new char[1024];
        var builder = new StringBuilder();
        while (true)
        {
            var count = await reader.ReadAsync(buffer.AsMemory(), cancellationToken);
            if (count == 0) return builder.ToString();
            builder.Append(buffer, 0, count);
            if (Encoding.UTF8.GetByteCount(builder.ToString()) > maximumBytes) throw new BuildException("Extension output exceeds its configured limit.");
        }
    }

    private static string Sha256(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
}
