namespace Njord.Bus.Sockets;

/// <summary>The side of a bus socket that processes the messages received, one at a time, in order.</summary>
internal interface ITransportMessageHandler
{
    /// <summary>Processes a received message. An exception closes the link: for a malformed or unexpected message.</summary>
    void Handle(TransportMessage message);

    /// <summary>Called once when the link closes; <paramref name="failure"/> is null for an orderly close.</summary>
    void OnClosed(Exception? failure);
}
