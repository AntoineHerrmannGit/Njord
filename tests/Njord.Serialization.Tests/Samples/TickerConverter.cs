using Njord.Serialization.Tests.Samples;

[assembly: Njord.Serialization.BusConverter(typeof(TickerConverter))]

namespace Njord.Serialization.Tests.Samples;

/// <summary>Writes a <see cref="Ticker"/> as its symbol.</summary>
public sealed class TickerConverter : IBusConverter<Ticker>
{
    public static int GetSerializedSize(Ticker value)
        => BusSize.OfString(value.ToString());

    public static void Write(ref BusWriter writer, Ticker value)
        => writer.WriteString(value.ToString());

    public static Ticker Read(ref BusReader reader)
        => new(reader.ReadString());
}
