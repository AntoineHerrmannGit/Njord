using Njord.Serialization;

namespace Njord.Bus.Tests.Samples;

[BusMessage(100)]
public sealed partial record PriceChanged(int Value);
