namespace Njord.Data.Sources;

/// <summary>Why a data provider did not return the data asked for, with its explanation.</summary>
/// <param name="Reason">The kind of failure.</param>
/// <param name="Message">What the provider said, for the user.</param>
public sealed record ProviderFailure(ProviderFailureReason Reason, string Message);
