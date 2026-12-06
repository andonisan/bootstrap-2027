namespace Bootstrap.Modules.Flags.Telemetry;

/// <summary>
/// The names of the Flags module's telemetry. The span and the duration of each use case come from the use case
/// decorator, under the source named <see cref="Name"/>; observability/telemetry-catalog.json lists the spans.
/// </summary>
internal static class FlagsTelemetry
{
    // Named after the assembly: the service defaults listen to every "Bootstrap.*" source and meter.
    public const string Name = "Bootstrap.Modules.Flags";

    public const string KeyTag = "flags.flag.key";
}
