using BenchmarkDotNet.Attributes;
using Njord.Bus.Frames;
using Njord.Bus.Protocol;
using Njord.Bus.Topics;
using Njord.Domain.Time;
using Njord.Serialization;

namespace Njord.Benchmarks.Reliability;

/// <summary>
/// What remembering the commands handled (docs/04-protocole-bus.md §9.10) costs a command handler, its memory full:
/// each new command pushes the oldest out; a copy is found and answered without calling the handler.
/// </summary>
[MemoryDiagnoser]
public class CommandDeduplicationBenchmarks
{
    private static readonly BusFrame _reply = new(
        BusEnvelope.Reply(new MessageTypeId(1), new BusTopic("_inbox.strategy"), Guid.CreateVersion7(), new Timestamp(0)), ReadOnlyMemory<byte>.Empty);

    private readonly CommandDeduplicator _deduplicator = new(CommandDeduplicationLimits.Default, TimeProvider.System);
    private Guid _remembered;

    [GlobalSetup]
    public void Fill()
    {
        for (var command = 0; command < CommandDeduplicationLimits.Default.MaximumCommands; command++)
        {
            NewCommand();
        }

        _remembered = Guid.CreateVersion7();
        _deduplicator.TryBegin(_remembered, out _);
        _deduplicator.Complete(_remembered, _reply);
    }

    [Benchmark(Baseline = true)]
    public void NewCommand()
    {
        var messageId = Guid.CreateVersion7();
        _deduplicator.TryBegin(messageId, out _);
        _deduplicator.Complete(messageId, _reply);
    }

    [Benchmark]
    public bool CopyOfACommand()
        => _deduplicator.TryBegin(_remembered, out _);
}
