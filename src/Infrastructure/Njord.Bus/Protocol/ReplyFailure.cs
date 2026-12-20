using Njord.Serialization;

namespace Njord.Bus.Protocol;

/// <summary>Reply sent instead of the expected one when a command or a request could not be handled.</summary>
/// <param name="Status">Why: <see cref="ReplyStatus.NoResponder"/> or <see cref="ReplyStatus.Failed"/>.</param>
/// <param name="Error">Explanation for the sender's logs and displays.</param>
[BusMessage(BusProtocolTypeIds.ReplyFailure)]
public sealed partial record ReplyFailure(ReplyStatus Status, string Error);
