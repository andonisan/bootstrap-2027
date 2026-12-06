namespace Bootstrap.BuildingBlocks.Features;

public interface IFlagGate
{
    ValueTask<bool> IsOnAsync(FeatureFlag flag, CancellationToken cancellationToken);

    ValueTask<IReadOnlyList<string>> OnAsync(CancellationToken cancellationToken);
}
