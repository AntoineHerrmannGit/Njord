using Njord.Bus.Frames;

namespace Njord.Bus.Delivery;

/// <summary>What waits for the handler of a subscription: a frame, or a gap at its place among the frames.</summary>
/// <param name="Frame">The frame; null for a gap.</param>
/// <param name="Gap">The gap; null for a frame.</param>
internal readonly record struct SubscriptionItem(BusFrame? Frame, BusGap? Gap);
