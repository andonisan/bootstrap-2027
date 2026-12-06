using System.Diagnostics;
using OpenTelemetry;

namespace Bootstrap.ServiceDefaults;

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
