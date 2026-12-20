namespace Njord.Serialization.Tests.Samples;

/// <summary>A class record decomposed through its primary constructor, with a nullable member.</summary>
public sealed record Leg(string Name, decimal Ratio, Side Side, DateOnly? Expiry);
