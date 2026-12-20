namespace Njord.Bus.Routing;

/// <summary>Where a subscription stands on the events of one producer on one topic.</summary>
/// <param name="Source">The producer and the topic.</param>
/// <param name="LastSequence">The last sequence number the subscription received from them.</param>
public readonly record struct ReplayPosition(ProducerTopic Source, long LastSequence);
