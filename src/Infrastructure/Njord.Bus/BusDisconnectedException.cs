namespace Njord.Bus;

/// <summary>
/// Nothing was sent: the process is not connected to the router of the bus at the moment (it is reconnecting, was
/// refused, or closed its connection). The caller decides whether to retry, show it, or give up.
/// </summary>
public sealed class BusDisconnectedException : IOException
{
    /// <summary>Creates the exception without a message.</summary>
    public BusDisconnectedException()
    {
    }

    /// <summary>Creates the exception with the reason of the disconnection.</summary>
    public BusDisconnectedException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception with the reason of the disconnection and its cause.</summary>
    public BusDisconnectedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
