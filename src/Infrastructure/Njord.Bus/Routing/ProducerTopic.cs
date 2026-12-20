using Njord.Bus.Topics;

namespace Njord.Bus.Routing;

/// <summary>The events of one producer on one topic: what a sequence number counts.</summary>
/// <param name="Producer">The client that publishes them.</param>
/// <param name="Topic">Their topic.</param>
public readonly record struct ProducerTopic(Guid Producer, BusTopic Topic);
