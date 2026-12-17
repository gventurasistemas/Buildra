using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace DataBuildra.Api;

public static class DataBuildraObservability
{
    public const string ServiceName = "DataBuildra.Api";
    public static readonly ActivitySource ActivitySource = new(ServiceName);
    public static readonly Meter Meter = new(ServiceName, "1.0.0");
    public static readonly Counter<long> Requests = Meter.CreateCounter<long>("databuildra.api.requests");
}
