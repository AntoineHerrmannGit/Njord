using Njord.Bus.Frames;

namespace Njord.Bus.Routing;

/// <summary>What the router answers a replay request: the events it still has, in the order it recorded them, and what it no longer has.</summary>
/// <param name="Frames">The events to deliver to the subscription.</param>
/// <param name="Gaps">The events missed for good.</param>
internal sealed record ReplayOutcome(IReadOnlyList<BusFrame> Frames, IReadOnlyList<BusGap> Gaps)
{
    public static ReplayOutcome Nothing { get; } = new([], []);
}
