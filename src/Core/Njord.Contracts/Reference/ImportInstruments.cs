using Njord.Serialization;

namespace Njord.Contracts.Reference;

/// <summary>
/// Command to the Host: import an instrument or a whole family from a provider into the reference (DATA-10). The Host
/// acknowledges at once, then publishes <see cref="InstrumentImportFinished"/> on the topic of
/// <see cref="ReferenceTopics.ImportFinished"/>. Subscribe to it before sending.
/// </summary>
/// <param name="ImportId">Chosen by the sender, to name the topic of this import; unique.</param>
/// <param name="Request">A Njord symbol, e.g. <c>EQ:AAPL.US</c>, or a family, e.g. <c>FUT:ES</c> or <c>OPT:SPXW</c>.</param>
/// <param name="Source">The source, e.g. <c>MASSIVE</c>; null when a single one is installed.</param>
[BusMessage(BusMessageTypeIds.ImportInstruments)]
public sealed partial record ImportInstruments(Guid ImportId, string Request, string? Source);
