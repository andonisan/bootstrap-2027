namespace Bootstrap.BuildingBlocks.Chaos;

public sealed class ChaosException : Exception
{
    public ChaosException()
        : base("Chaos: this request failed on purpose.")
    {
    }

    public ChaosException(string message)
        : base(message)
    {
    }

    public ChaosException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
