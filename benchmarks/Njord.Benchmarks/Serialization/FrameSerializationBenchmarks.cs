using BenchmarkDotNet.Attributes;
using Njord.Bus.Frames;
using Njord.Bus.Topics;
using Njord.Contracts.MarketData;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Serialization;

namespace Njord.Benchmarks.Serialization;

/// <summary>
/// Writing and reading a quote, the most frequent message: its payload alone, then the whole frame that crosses the
/// socket, envelope included.
/// </summary>
[MemoryDiagnoser]
public class FrameSerializationBenchmarks
{
    private static readonly Timestamp _morning = Timestamp.FromDateTime(new DateTime(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc));

    private readonly byte[] _buffer = new byte[1024];
    private QuoteUpdate _quote;
    private byte[] _payload = [];
    private BusFrame _frame = null!;
    private byte[] _frameBytes = [];

    [GlobalSetup]
    public void Prepare()
    {
        _quote = new QuoteUpdate(
            new InstrumentId(1842), _morning, Price.FromDecimal(101.25m), Quantity.FromDecimal(300m), Price.FromDecimal(101.5m), Quantity.FromDecimal(200m));
        _payload = new byte[BusPayload.GetSize(_quote)];
        BusPayload.Write(_payload, _quote);
        var envelope = BusEnvelope.Event(QuoteUpdate.MessageType, new BusTopic("md.quote.1842"), Guid.CreateVersion7(), 42, _morning);
        _frame = new BusFrame(envelope, _payload);
        _frameBytes = new byte[BusFrameCodec.GetSize(_frame)];
        BusFrameCodec.Write(_frameBytes, _frame);
    }

    [Benchmark]
    public int WriteQuote()
        => BusPayload.Write(_buffer, _quote);

    [Benchmark]
    public QuoteUpdate ReadQuote()
        => BusPayload.Read<QuoteUpdate>(_payload);

    [Benchmark]
    public int WriteFrame()
        => BusFrameCodec.Write(_buffer, _frame);

    [Benchmark]
    public BusFrame ReadFrame()
        => BusFrameCodec.Read(_frameBytes);
}
