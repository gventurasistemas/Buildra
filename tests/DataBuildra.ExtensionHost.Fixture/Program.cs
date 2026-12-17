using System.Text.Json;

namespace DataBuildra.ExtensionHost.Fixture;

public static class ExtensionHostMarker;

public static class Program
{
    public static async Task<int> Main()
    {
        using var request = await JsonDocument.ParseAsync(Console.OpenStandardInput());
        var operation = request.RootElement.GetProperty("operation").GetString();
        if (operation is "flood_stdout" or "flood_stderr")
        {
            var writer = operation == "flood_stdout" ? Console.Out : Console.Error;
            var chunk = new string('x', 8192);
            while (true)
            {
                await writer.WriteAsync(chunk);
                await writer.FlushAsync();
            }
        }
        if (string.Equals(operation, "sleep", StringComparison.Ordinal))
            await Task.Delay(TimeSpan.FromSeconds(5));

        var message = request.RootElement
            .GetProperty("parameters")
            .GetProperty("message")
            .GetProperty("value")
            .GetString();
        var response = new
        {
            success = true,
            processId = Environment.ProcessId,
            outputs = new Dictionary<string, object?>
            {
                ["echo"] = message,
                ["allowed"] = Environment.GetEnvironmentVariable("DATABUILDRA_ALLOWED"),
                ["secret"] = Environment.GetEnvironmentVariable("DATABUILDRA_SECRET")
            },
            error = (string?)null
        };
        await JsonSerializer.SerializeAsync(Console.OpenStandardOutput(), response);
        return 0;
    }
}
