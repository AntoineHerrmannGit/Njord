using Njord.Serialization;

namespace Njord.Bus.Tests.Samples;

[BusMessage(104)]
public sealed partial record RunJob(string Name);
