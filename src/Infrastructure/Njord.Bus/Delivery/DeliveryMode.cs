namespace Njord.Bus.Delivery;

/// <summary>What a subscriber receives when it is slower than the producers.</summary>
public enum DeliveryMode
{
    /// <summary>Every message, in order: for business events, never lost.</summary>
    EveryMessage,

    /// <summary>
    /// Only the latest message of each topic not handled yet: for display flows (prices, positions). A slow subscriber
    /// never slows a producer and never lags behind.
    /// </summary>
    LatestPerTopic,
}
