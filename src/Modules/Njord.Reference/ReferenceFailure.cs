namespace Njord.Reference;

/// <summary>Why a provider could not describe what was asked, with a message for the user.</summary>
/// <param name="Reason">The kind of failure.</param>
/// <param name="Message">What happened, for the user.</param>
public sealed record ReferenceFailure(ReferenceFailureReason Reason, string Message);
