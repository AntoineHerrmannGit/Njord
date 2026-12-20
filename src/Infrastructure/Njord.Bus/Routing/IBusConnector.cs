namespace Njord.Bus.Routing;

/// <summary>Opens connections to a router.</summary>
public interface IBusConnector
{
    /// <summary>Connects a client; the router delivers its frames to <paramref name="receiver"/>.</summary>
    IBusConnection Connect(IFrameReceiver receiver);
}
