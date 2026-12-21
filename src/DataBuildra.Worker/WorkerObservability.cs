using System.Diagnostics;

namespace DataBuildra.Worker;

public static class WorkerObservability
{
    public const string ServiceName = "DataBuildra.Worker";
    public static readonly ActivitySource ActivitySource = new(ServiceName);
}
