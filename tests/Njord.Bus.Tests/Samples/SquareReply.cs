using Njord.Serialization;

namespace Njord.Bus.Tests.Samples;

[BusMessage(103)]
public sealed partial record SquareReply(int Value);
