namespace Bootstrap.BuildingBlocks.Chaos;

public enum ChaosFault
{
    None = 0,
    Latency = 1,
    Errors = 2,
}

public sealed record ChaosState(ChaosFault Fault, int DelayMilliseconds)
{
    public static ChaosState Off { get; } = new(ChaosFault.None, 0);
}

/// <summary>The fault the API injects into every /api request. Registered only when chaos is enabled in Development.</summary>
public sealed class ChaosSwitch
{
    private volatile ChaosState _state = ChaosState.Off;

    public ChaosState State => _state;

    public void Set(ChaosState state) => _state = state;
}
