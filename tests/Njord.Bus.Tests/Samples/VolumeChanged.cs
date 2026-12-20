using Njord.Serialization;

namespace Njord.Bus.Tests.Samples;

[BusMessage(101)]
public sealed partial record VolumeChanged(int Value);
