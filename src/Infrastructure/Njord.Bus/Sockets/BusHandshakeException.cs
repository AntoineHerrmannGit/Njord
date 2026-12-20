namespace Njord.Bus.Sockets;

/// <summary>
/// The router refused the connection of a process, or did not answer it: the installation is inconsistent (contracts
/// or bus protocol of another version), or the socket is not a bus router.
/// </summary>
public sealed class BusHandshakeException : Exception
{
    /// <summary>Creates the exception without message.</summary>
    public BusHandshakeException()
    {
    }

    /// <summary>Creates the exception with the reason of the refusal.</summary>
    public BusHandshakeException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception with the reason of the refusal and its cause.</summary>
    public BusHandshakeException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
