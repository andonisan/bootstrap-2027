namespace Bootstrap.BuildingBlocks.Messaging;

/// <summary>
/// A message no attempt can handle: its payload does not read as its event type. Retrying cannot fix it, so the outbox
/// gives it up on the first attempt, unlike a transient failure (a timeout, the mail server or SQL Server down).
/// </summary>
public sealed class PoisonMessageException : Exception
{
    public PoisonMessageException()
    {
    }

    public PoisonMessageException(string message)
        : base(message)
    {
    }

    public PoisonMessageException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
