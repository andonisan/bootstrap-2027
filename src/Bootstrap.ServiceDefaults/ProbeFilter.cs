using System.Diagnostics;
using OpenTelemetry;

namespace Bootstrap.ServiceDefaults;

/// <summary>
/// Leaves the health probes out of the traces. ASP.NET Core sets <c>url.path</c> when it starts the request span, so the
/// span, and every span under it, is marked as not recorded before anything is exported.
/// </summary>
internal sealed class ProbeFilter(string source, params string[] paths) : BaseProcessor<Activity>
{
    public override void OnStart(Activity data)
    {
        if (!string.Equals(data.Source.Name, source, StringComparison.Ordinal) || data.GetTagItem("url.path") is not string path)
            return;
        if (!paths.Any(probe => IsUnder(path, probe)))
            return;
        data.IsAllDataRequested = false;
        data.ActivityTraceFlags &= ~ActivityTraceFlags.Recorded;
    }

    internal static bool IsUnder(string path, string probe) =>
        path.StartsWith(probe, StringComparison.Ordinal) && (path.Length == probe.Length || path[probe.Length] == '/');
}
