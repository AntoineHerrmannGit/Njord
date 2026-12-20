using Njord.Bus.Topics;

namespace Njord.Bus;

/// <summary>A subscription of the process missed events for good.</summary>
public sealed class BusGapDetectedEventArgs : EventArgs
{
    /// <summary>Describes the gap of a subscription.</summary>
    public BusGapDetectedEventArgs(TopicPattern pattern, BusGap gap)
    {
        Pattern = pattern;
        Gap = gap;
    }

    /// <summary>The pattern of the subscription.</summary>
    public TopicPattern Pattern { get; }

    /// <summary>What it missed.</summary>
    public BusGap Gap { get; }
}
