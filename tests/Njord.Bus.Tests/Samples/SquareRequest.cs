using Njord.Serialization;

namespace Njord.Bus.Tests.Samples;

[BusMessage(102)]
public sealed partial record SquareRequest(int Value);
